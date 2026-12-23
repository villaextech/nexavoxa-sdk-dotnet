using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace NexaVoxa.Core;

/// <summary>Which retry rules apply to a request.</summary>
internal enum RequestKind
{
    /// <summary>GET and DELETE.</summary>
    Read,

    /// <summary>An authenticated POST or PATCH: it carries an Idempotency-Key.</summary>
    Write,

    /// <summary><c>Calls.CreateBrowserAsync</c>, which cannot carry an Idempotency-Key.</summary>
    UnauthenticatedWrite,
}

/// <summary>
/// When to retry a request, and how long to wait first. The policy, the same in every
/// NexaVoxa library:
/// <list type="bullet">
/// <item>Reads (GET) and deletes (DELETE) are retried after a connection error, a timeout, or a
/// 408, 429, 500, 502, 503 or 504. A DELETE whose first try succeeded but whose answer was lost
/// is sent again, and that retry can raise <see cref="NotFoundException"/>.</item>
/// <item>Writes (POST, PATCH) carry an Idempotency-Key. The API stores each write's answer under
/// its key and replays it to a retry, except answers 5xx, 401, 402, 403 and 429, which it does
/// not store (a retry after those runs the write again). It gives a body over 1 MiB no
/// idempotency at all. So a write is retried only: when the API refused it before acting (429,
/// 503, or 409 <c>idempotency_in_progress</c>: the first try with the same key is still running);
/// when it never reached the API (the connection could not be made); after a timeout or a
/// dropped connection, only when it carries a key and its body is at most 1 MiB, so that the API
/// answers the retry from its record. A 500, 502 or 504 on a write is raised, not retried: the
/// write may have happened. So is every other 409: <c>idempotency_result_unknown</c> means an
/// earlier try with the same key started and may have taken effect, so the API runs nothing and
/// the caller must check what happened, then send again with a new key.</item>
/// <item><c>Calls.CreateBrowserAsync</c> cannot carry a key: it is retried only when it never
/// reached the API, or on 429.</item>
/// <item>A <c>Retry-After</c> longer than 60 seconds is not waited for: the error is raised at
/// once (a <see cref="RateLimitException"/> carries <c>RetryAfter</c>).</item>
/// </list>
/// </summary>
internal static class RetryPolicy
{
    private static readonly HashSet<int> ReadRetryStatuses = new() { 408, 429, 500, 502, 503, 504 };

    // Answers that mean the API refused the write before acting on it.
    private static readonly HashSet<int> WriteRetryStatuses = new() { 429, 503 };

    private static readonly HashSet<int> UnauthenticatedWriteRetryStatuses = new() { 429 };

    /// <summary>
    /// Whether a request that failed with no answer may be sent again.
    /// </summary>
    /// <param name="neverSent">The request never left (the connection could not be made).</param>
    /// <param name="kind">Which retry rules apply.</param>
    /// <param name="replayable">The request carries an Idempotency-Key and its body is at most
    /// 1 MiB, so the API answers a repeat from its record instead of acting again.</param>
    public static bool ShouldRetryException(bool neverSent, RequestKind kind, bool replayable)
    {
        if (neverSent)
        {
            return true;
        }

        // A timeout or a dropped connection: the request may have reached the API.
        if (kind == RequestKind.Read)
        {
            return true;
        }

        return kind == RequestKind.Write && replayable;
    }

    /// <summary>Whether an error answer is worth another try (<c>Retry-After</c> is checked apart).</summary>
    public static bool ShouldRetryResponse(int status, string? errorCode, RequestKind kind)
    {
        if (kind == RequestKind.Read)
        {
            return ReadRetryStatuses.Contains(status);
        }

        if (kind == RequestKind.UnauthenticatedWrite)
        {
            return UnauthenticatedWriteRetryStatuses.Contains(status);
        }

        if (status == 409)
        {
            return errorCode == "idempotency_in_progress";
        }

        return WriteRetryStatuses.Contains(status);
    }

    /// <summary>The API's <c>error.code</c> in an error response, if it has one.</summary>
    public static string? ErrorCode(byte[] body)
    {
        if (!Json.TryParse(body, out var document))
        {
            return null;
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("error", out var error)
                && error.ValueKind == JsonValueKind.Object
                && error.TryGetProperty("code", out var code)
                && code.ValueKind == JsonValueKind.String)
            {
                return code.GetString();
            }
        }

        return null;
    }

    /// <summary>
    /// The wait <c>Retry-After</c> asks for (delta seconds or an HTTP date), or null when it is
    /// absent or unreadable. A date in the past, a negative number or NaN is a wait of zero.
    /// </summary>
    public static TimeSpan? ParseRetryAfter(string? raw, DateTimeOffset now)
    {
        if (raw is null)
        {
            return null;
        }

        var text = raw.Trim();
        double seconds;
        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            seconds = number;
        }
        else if (DateTimeOffset.TryParse(
                     text,
                     CultureInfo.InvariantCulture,
                     DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.AssumeUniversal,
                     out var when))
        {
            seconds = (when - now).TotalSeconds;
        }
        else
        {
            return null;
        }

        if (double.IsNaN(seconds) || seconds < 0)
        {
            return TimeSpan.Zero; // in the past
        }

        // Longer than any wait the client sits through: kept as "too long", never overflows.
        return seconds >= TimeSpan.MaxValue.TotalSeconds ? TimeSpan.MaxValue : TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Whether the API asked for a longer wait than the client sits through.</summary>
    public static bool RetryAfterTooLong(string? retryAfter, DateTimeOffset now)
    {
        var wait = ParseRetryAfter(retryAfter, now);
        return wait is not null && wait.Value > Constants.MaxRetryAfter;
    }

    /// <summary>
    /// How long to wait before retry number <paramref name="retriesDone"/> + 1. The server's
    /// <c>Retry-After</c> wins when it sent one. Otherwise exponential backoff from 0.5 seconds,
    /// at most 8 seconds, with up to 25% jitter so that many clients do not retry in step.
    /// </summary>
    /// <param name="retriesDone">Retries already made (0 before the first retry).</param>
    /// <param name="retryAfter">The <c>Retry-After</c> header of the answer, or null.</param>
    /// <param name="random">A number in [0, 1): the jitter.</param>
    /// <param name="now">This machine's clock, for a <c>Retry-After</c> date.</param>
    public static TimeSpan RetryDelay(int retriesDone, string? retryAfter, double random, DateTimeOffset now)
    {
        var fromServer = ParseRetryAfter(retryAfter, now);
        if (fromServer is not null)
        {
            return fromServer.Value < Constants.MaxRetryAfter ? fromServer.Value : Constants.MaxRetryAfter;
        }

        var backoff = Math.Min(
            Constants.InitialRetryDelay.TotalSeconds * Math.Pow(2, retriesDone),
            Constants.MaxRetryDelay.TotalSeconds);
        var jitter = 1 - (0.25 * random);
        return TimeSpan.FromSeconds(Math.Max(backoff * jitter, 0));
    }
}
