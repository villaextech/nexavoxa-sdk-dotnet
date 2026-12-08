using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa;

/// <summary>
/// Checking that a webhook delivery came from NexaVoxa. Works offline: no client, no API key.
/// </summary>
/// <remarks>
/// Every delivery is a POST with <c>X-NexaVoxa-Signature: t=&lt;unix seconds&gt;,v1=&lt;hex&gt;</c>,
/// where <c>v1</c> is the lowercase hex HMAC-SHA256 of <c>"&lt;t&gt;." + &lt;raw body&gt;</c> keyed
/// with the endpoint's signing secret (<c>whsec_...</c>). A delivery is genuine when <c>v1</c>
/// matches (compared in constant time) and <c>t</c> is within the tolerance of this machine's
/// clock.
/// </remarks>
/// <example>
/// In an ASP.NET Core minimal API (read the body as bytes, before anything parses it):
/// <code>
/// app.MapPost("/webhooks/nexavoxa", async (HttpRequest request) =>
/// {
///     using var buffer = new MemoryStream();
///     await request.Body.CopyToAsync(buffer);
///     try
///     {
///         var evt = NexaVoxaWebhook.Verify(
///             buffer.ToArray(),
///             request.Headers["X-NexaVoxa-Signature"].ToString(),
///             secret);
///         // handle evt.Event, evt.Data
///         return Results.Ok();
///     }
///     catch (WebhookVerificationException)
///     {
///         return Results.BadRequest();
///     }
/// });
/// </code>
/// </example>
public static class NexaVoxaWebhook
{
    /// <summary>The header a delivery's signature comes in: <c>X-NexaVoxa-Signature</c>.</summary>
    public const string SignatureHeader = Constants.SignatureHeader;

    /// <summary>The default tolerance: 300 seconds either way.</summary>
    public static readonly TimeSpan DefaultTolerance = Constants.DefaultWebhookTolerance;

    private const string Malformed =
        "Malformed " + Constants.SignatureHeader + " header: expected t=<unix seconds>,v1=<hex>.";

    private const string MissingHeader =
        "No " + Constants.SignatureHeader + " header: this request was not sent by NexaVoxa.";

    /// <summary>Checks a delivery and returns its event.</summary>
    /// <param name="payload">The request body exactly as it arrived. A parsed and re-serialised body never matches.</param>
    /// <param name="signatureHeader">The <c>X-NexaVoxa-Signature</c> header's value (null when the request had none).</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">
    /// Refuse a delivery signed more than this long from now, either way (default 300 seconds).
    /// Stops a captured delivery from being replayed later.
    /// </param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">
    /// The header is missing or malformed, the signature does not match, the timestamp is outside
    /// the tolerance, or the body is not a NexaVoxa event in JSON. Also, before anything else, when
    /// <paramref name="tolerance"/> is negative.
    /// </exception>
    public static WebhookEvent Verify(byte[] payload, string? signatureHeader, string secret, TimeSpan? tolerance = null) =>
        Verify(payload, signatureHeader, secret, tolerance, DateTimeOffset.UtcNow);

    /// <summary>Checks a delivery whose body you have as text (the undecoded UTF-8 text) and returns its event.</summary>
    /// <param name="payload">The request body exactly as it arrived.</param>
    /// <param name="signatureHeader">The <c>X-NexaVoxa-Signature</c> header's value (null when the request had none).</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">Refuse a delivery signed more than this long from now (default 300 seconds).</param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">The delivery is not a genuine, recent NexaVoxa event.</exception>
    public static WebhookEvent Verify(string payload, string? signatureHeader, string secret, TimeSpan? tolerance = null) =>
        Verify(Utf8(payload), signatureHeader, secret, tolerance, DateTimeOffset.UtcNow);

    /// <summary>
    /// Checks a delivery, finding the signature among all the request's headers (the name is
    /// matched without regard to letter case), and returns its event.
    /// </summary>
    /// <param name="payload">The request body exactly as it arrived.</param>
    /// <param name="headers">The request's headers.</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">Refuse a delivery signed more than this long from now (default 300 seconds).</param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">The delivery is not a genuine, recent NexaVoxa event.</exception>
    public static WebhookEvent Verify(
        byte[] payload,
        IEnumerable<KeyValuePair<string, string>> headers,
        string secret,
        TimeSpan? tolerance = null) =>
        Verify(payload, FindHeader(headers), secret, tolerance, DateTimeOffset.UtcNow);

    /// <summary>
    /// Checks a delivery, finding the signature among all the request's headers as frameworks
    /// hand them over (several values per name, as in <c>HttpRequestHeaders</c>), and returns its
    /// event.
    /// </summary>
    /// <param name="payload">The request body exactly as it arrived.</param>
    /// <param name="headers">The request's headers.</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">Refuse a delivery signed more than this long from now (default 300 seconds).</param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">The delivery is not a genuine, recent NexaVoxa event.</exception>
    public static WebhookEvent Verify(
        byte[] payload,
        IEnumerable<KeyValuePair<string, IEnumerable<string>>> headers,
        string secret,
        TimeSpan? tolerance = null) =>
        Verify(payload, FindHeader(headers), secret, tolerance, DateTimeOffset.UtcNow);

    /// <summary>
    /// The <c>X-NexaVoxa-Signature</c> value the API sends for <paramref name="payload"/> at
    /// <paramref name="timestamp"/>. For tests of your own webhook handler: sign a sample body the
    /// way the API does.
    /// </summary>
    /// <param name="payload">The body.</param>
    /// <param name="secret">The signing secret.</param>
    /// <param name="timestamp">The signing time, in Unix seconds.</param>
    /// <returns><c>t=&lt;timestamp&gt;,v1=&lt;hex&gt;</c>.</returns>
    public static string ComputeSignature(byte[] payload, string secret, long timestamp)
    {
        Guard.NotNull(payload, nameof(payload));

        Guard.NotNull(secret, nameof(secret));

        return "t=" + timestamp.ToString(CultureInfo.InvariantCulture) + ",v1=" + Hex(Mac(payload, secret, timestamp));
    }

    /// <summary>The <c>X-NexaVoxa-Signature</c> value the API sends for a text body.</summary>
    /// <param name="payload">The body (sent as UTF-8).</param>
    /// <param name="secret">The signing secret.</param>
    /// <param name="timestamp">The signing time, in Unix seconds.</param>
    /// <returns><c>t=&lt;timestamp&gt;,v1=&lt;hex&gt;</c>.</returns>
    public static string ComputeSignature(string payload, string secret, long timestamp) =>
        ComputeSignature(Utf8(payload), secret, timestamp);

    /// <summary>The check itself, at a given time (tests pass a fixed one).</summary>
    internal static WebhookEvent Verify(
        byte[] payload,
        string? signatureHeader,
        string secret,
        TimeSpan? tolerance,
        DateTimeOffset now)
    {
        var maxSkew = tolerance ?? Constants.DefaultWebhookTolerance;
        if (maxSkew < TimeSpan.Zero)
        {
            throw new WebhookVerificationException("tolerance must be a finite number of seconds, 0 or more.");
        }

        if (string.IsNullOrEmpty(secret))
        {
            throw new WebhookVerificationException("No webhook secret: pass the endpoint's whsec_... secret.");
        }

        Guard.NotNull(payload, nameof(payload));

        if (signatureHeader is null)
        {
            throw new WebhookVerificationException(MissingHeader);
        }

        var (timestamp, signatures) = Parse(signatureHeader);
        var expected = Encoding.ASCII.GetBytes(Hex(Mac(payload, secret, timestamp)));
        var matched = false;
        foreach (var given in signatures)
        {
            // Every candidate is compared, in constant time, whatever matched before.
            matched |= FixedTimeEquals(expected, given);
        }

        if (!matched)
        {
            throw new WebhookVerificationException("The signature does not match: wrong secret, or the body was changed.");
        }

        var skew = Math.Abs((now - DateTimeOffset.FromUnixTimeSeconds(0)).TotalSeconds - timestamp);
        if (skew > maxSkew.TotalSeconds)
        {
            throw new WebhookVerificationException(
                $"The delivery was signed {Math.Floor(skew).ToString("F0", CultureInfo.InvariantCulture)} seconds from now, "
                + $"outside the {maxSkew.TotalSeconds.ToString("G", CultureInfo.InvariantCulture)}-second tolerance: "
                + "a replay, or this clock is wrong.");
        }

        if (!Json.TryParse(payload, out var document))
        {
            throw new WebhookVerificationException("The delivery body is not JSON.");
        }

        using (document)
        {
            if (document.RootElement.ValueKind != JsonValueKind.Object)
            {
                throw new WebhookVerificationException("The delivery body is not a JSON object.");
            }

            try
            {
                return document.RootElement.Deserialize(NexaVoxaJsonContext.Default.WebhookEvent)
                    ?? throw new WebhookVerificationException("The delivery is signed, but its body is not a NexaVoxa event.");
            }
            catch (JsonException e)
            {
                throw new WebhookVerificationException("The delivery is signed, but its body is not a NexaVoxa event.", e);
            }
        }
    }

    private static (long Timestamp, List<byte[]> Signatures) Parse(string header)
    {
        foreach (var ch in header)
        {
            if (ch > 0x7F)
            {
                throw new WebhookVerificationException(Malformed);
            }
        }

        string? timestamp = null;
        var signatures = new List<byte[]>();
        foreach (var part in header.Split(','))
        {
            var trimmed = part.Trim();
            var equals = trimmed.IndexOf('=');
            if (equals < 0)
            {
                continue;
            }

            var key = trimmed.Substring(0, equals);
            var value = trimmed.Substring(equals + 1);
            if (key == "t")
            {
                timestamp = value;
            }
            else if (key == "v1" && IsSignature(value))
            {
                signatures.Add(Encoding.ASCII.GetBytes(value));
            }
        }

        if (timestamp is null || !IsTimestamp(timestamp) || signatures.Count == 0)
        {
            throw new WebhookVerificationException(Malformed);
        }

        return (long.Parse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture), signatures);
    }

    // t: ASCII digits only, and few enough to be a real time.
    private static bool IsTimestamp(string value)
    {
        if (value.Length is < 1 or > 15)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (ch is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    // v1: an HMAC-SHA256 in lowercase hex. Anything else is ignored, never compared.
    private static bool IsSignature(string value)
    {
        if (value.Length != 64)
        {
            return false;
        }

        foreach (var ch in value)
        {
            if (ch is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))
            {
                return false;
            }
        }

        return true;
    }

    private static string? FindHeader(IEnumerable<KeyValuePair<string, string>> headers)
    {
        Guard.NotNull(headers, nameof(headers));

        foreach (var header in headers)
        {
            if (string.Equals(header.Key, Constants.SignatureHeader, StringComparison.OrdinalIgnoreCase))
            {
                return header.Value;
            }
        }

        return null;
    }

    private static string? FindHeader(IEnumerable<KeyValuePair<string, IEnumerable<string>>> headers)
    {
        Guard.NotNull(headers, nameof(headers));

        foreach (var header in headers)
        {
            if (string.Equals(header.Key, Constants.SignatureHeader, StringComparison.OrdinalIgnoreCase))
            {
                return header.Value is null ? null : string.Join(",", header.Value);
            }
        }

        return null;
    }

    private static byte[] Mac(byte[] payload, string secret, long timestamp)
    {
        var prefix = Encoding.ASCII.GetBytes(timestamp.ToString(CultureInfo.InvariantCulture) + ".");
        var message = new byte[prefix.Length + payload.Length];
        Buffer.BlockCopy(prefix, 0, message, 0, prefix.Length);
        Buffer.BlockCopy(payload, 0, message, prefix.Length, payload.Length);
        using var hmac = new HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return hmac.ComputeHash(message);
    }

    private static string Hex(byte[] bytes)
    {
        var builder = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }

#if NET5_0_OR_GREATER
    private static bool FixedTimeEquals(byte[] left, byte[] right) =>
        CryptographicOperations.FixedTimeEquals(left, right);
#else
    // As CryptographicOperations.FixedTimeEquals does: neither inlined nor optimized, so the JIT
    // cannot turn the loop into one that stops at the first difference.
    [System.Runtime.CompilerServices.MethodImpl(
        System.Runtime.CompilerServices.MethodImplOptions.NoInlining | System.Runtime.CompilerServices.MethodImplOptions.NoOptimization)]
    private static bool FixedTimeEquals(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }

        var difference = 0;
        for (var i = 0; i < left.Length; i++)
        {
            difference |= left[i] ^ right[i];
        }

        return difference == 0;
    }
#endif

    private static byte[] Utf8(string payload) =>
        payload is null ? throw new ArgumentNullException(nameof(payload)) : Encoding.UTF8.GetBytes(payload);
}
