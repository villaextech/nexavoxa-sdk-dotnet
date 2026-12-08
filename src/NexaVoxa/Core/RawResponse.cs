using System;
using System.Collections.Generic;
using System.Text.Json;

namespace NexaVoxa.Core;

/// <summary>An answer, read whole: status, headers and body.</summary>
internal sealed class RawResponse
{
    public RawResponse(
        int statusCode,
        IReadOnlyDictionary<string, string> headers,
        byte[] body,
        string method,
        string path,
        ApiResponse response)
    {
        StatusCode = statusCode;
        Headers = headers;
        Body = body;
        Method = method;
        Path = path;
        Response = response;
    }

    public int StatusCode { get; }

    public IReadOnlyDictionary<string, string> Headers { get; }

    public byte[] Body { get; }

    /// <summary>The request's method, for messages.</summary>
    public string Method { get; }

    /// <summary>The request's URL path, for messages.</summary>
    public string Path { get; }

    public ApiResponse Response { get; }
}

/// <summary>What an error answer said, read once, for <see cref="ApiException"/>.</summary>
internal sealed class ApiErrorDetails
{
    public ApiErrorDetails(
        int statusCode,
        string? code,
        string message,
        string? requestId,
        IReadOnlyList<ApiFieldError> errors,
        string rawBody,
        JsonElement? body,
        IReadOnlyDictionary<string, string> headers,
        TimeSpan? retryAfter)
    {
        StatusCode = statusCode;
        Code = code;
        Message = message;
        RequestId = requestId;
        Errors = errors;
        RawBody = rawBody;
        Body = body;
        Headers = headers;
        RetryAfter = retryAfter;
    }

    public int StatusCode { get; }

    public string? Code { get; }

    public string Message { get; }

    public string? RequestId { get; }

    public IReadOnlyList<ApiFieldError> Errors { get; }

    public string RawBody { get; }

    public JsonElement? Body { get; }

    public IReadOnlyDictionary<string, string> Headers { get; }

    public TimeSpan? RetryAfter { get; }
}
