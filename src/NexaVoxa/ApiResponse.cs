using System;
using System.Collections.Generic;
using NexaVoxa.Core;

namespace NexaVoxa;

/// <summary>The HTTP response an object or a page came in: status, headers and request id.</summary>
public sealed class ApiResponse
{
    internal ApiResponse(int statusCode, IReadOnlyDictionary<string, string> headers)
    {
        StatusCode = statusCode;
        Headers = headers;
        RequestId = headers.TryGetValue(Constants.RequestIdHeader, out var requestId) ? requestId : null;
        IdempotentReplayed = headers.TryGetValue(Constants.ReplayedHeader, out var replayed)
            && string.Equals(replayed.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The HTTP status, e.g. 200.</summary>
    public int StatusCode { get; }

    /// <summary>
    /// The response headers, names compared without regard to letter case. A header sent more
    /// than once has its values joined with <c>", "</c>.
    /// </summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>The request's id (<c>X-Request-Id</c>, <c>req_...</c>). Quote it to support.</summary>
    public string? RequestId { get; }

    /// <summary>
    /// Whether the API answered from its record of an earlier request with the same
    /// Idempotency-Key (<c>Idempotent-Replayed: true</c>), rather than doing the work again.
    /// </summary>
    public bool IdempotentReplayed { get; }

    /// <inheritdoc />
    public override string ToString() =>
        RequestId is null
            ? $"ApiResponse({StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)})"
            : $"ApiResponse({StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)}, request_id: {RequestId})";
}
