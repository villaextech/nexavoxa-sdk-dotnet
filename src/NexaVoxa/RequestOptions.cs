using System;
using System.Collections.Generic;

namespace NexaVoxa;

/// <summary>
/// Settings for one request, passed as the <c>options</c> argument of any method. Everything
/// left null keeps the client's setting.
/// </summary>
/// <example>
/// <code>
/// var call = await client.Calls.CreateAsync(
///     new CallCreateParams { AgentId = 42, To = "+14155550100" },
///     new RequestOptions { IdempotencyKey = "order-1234-call", Timeout = TimeSpan.FromSeconds(20) });
/// </code>
/// </example>
public sealed class RequestOptions
{
    /// <summary>
    /// Your own <c>Idempotency-Key</c>, for a method that sends one (every POST and PATCH but
    /// <c>Calls.CreateBrowserAsync</c>). The library makes one per call otherwise, the same on
    /// every retry; pass your own to repeat a request safely from another process. Printable
    /// ASCII only. Setting it on a method that takes none throws <see cref="ArgumentException"/>.
    /// </summary>
    public string? IdempotencyKey { get; set; }

    /// <summary>
    /// How long each attempt may take, from sending to the end of the answer, instead of the
    /// client's <see cref="NexaVoxaClientOptions.Timeout"/>.
    /// <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> means no timeout.
    /// </summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>How many times to retry, instead of the client's <see cref="NexaVoxaClientOptions.MaxRetries"/>; 0 for none.</summary>
    public int? MaxRetries { get; set; }

    /// <summary>
    /// Headers to add to the request. They are sent last, so they replace the library's own
    /// (an <c>Idempotency-Key</c> here, in any letter case, replaces the library's key).
    /// </summary>
    public IReadOnlyDictionary<string, string>? ExtraHeaders { get; set; }

    /// <summary>Query parameters to add, for parameters this version does not know; they replace ones of the same name.</summary>
    public IReadOnlyDictionary<string, object?>? ExtraQuery { get; set; }

    /// <summary>
    /// Fields to add to the JSON body, for fields this version does not know; they replace ones
    /// of the same name. Not for <c>KnowledgeBases.Documents.UploadAsync</c> (a file, not JSON).
    /// </summary>
    public IReadOnlyDictionary<string, object?>? ExtraBody { get; set; }
}
