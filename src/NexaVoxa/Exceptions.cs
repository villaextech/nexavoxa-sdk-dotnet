using System;
using System.Collections.Generic;
using System.Text.Json;
using NexaVoxa.Core;

namespace NexaVoxa;

/// <summary>
/// The base class of every exception this library throws.
/// </summary>
/// <remarks>
/// An error the API answered with is an <see cref="ApiException"/> (or one of its subclasses,
/// chosen by HTTP status) and carries the API's stable <see cref="ApiException.Code"/>. Branch on
/// the code, not on the message: the message is for people and may change. Network trouble is
/// separate: <see cref="ApiConnectionException"/> when the API could not be reached, and its
/// subclass <see cref="ApiTimeoutException"/> when it did not answer in time. A success whose body
/// is not what this version expects is an <see cref="ApiResponseValidationException"/>. Invalid
/// arguments throw <see cref="ArgumentException"/> before anything is sent, and cancelling through
/// your <see cref="System.Threading.CancellationToken"/> throws
/// <see cref="OperationCanceledException"/>.
/// </remarks>
public class NexaVoxaException : Exception
{
    /// <summary>Creates the exception.</summary>
    public NexaVoxaException()
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public NexaVoxaException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public NexaVoxaException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>One field or item at fault, from <see cref="ApiException.Errors"/>.</summary>
public sealed class ApiFieldError
{
    internal ApiFieldError(JsonElement raw)
    {
        Raw = raw;
        Field = Text(raw, "field");
        Message = Text(raw, "message");
        Name = Text(raw, "name");
        AgentId = raw.TryGetProperty("agent_id", out var agentId) && agentId.ValueKind == JsonValueKind.Number
            && agentId.TryGetInt64(out var id)
            ? id
            : null;
    }

    /// <summary>The field, e.g. <c>to</c> or <c>contacts.3.to</c> (for <c>validation_error</c>).</summary>
    public string? Field { get; }

    /// <summary>What is wrong with it.</summary>
    public string? Message { get; }

    /// <summary>The missing variable's name (for <c>missing_variables</c>).</summary>
    public string? Name { get; }

    /// <summary>The agent that uses the object (for <c>in_use</c>).</summary>
    public long? AgentId { get; }

    /// <summary>The whole entry, as the API sent it.</summary>
    public JsonElement Raw { get; }

    /// <inheritdoc />
    public override string ToString() =>
        Field is null ? Message ?? Raw.GetRawText() : $"{Field}: {Message}";

    private static string? Text(JsonElement raw, string name) =>
        raw.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}

/// <summary>
/// The API answered with an error. Its type follows the HTTP status:
/// <see cref="BadRequestException"/> (400), <see cref="AuthenticationException"/> (401),
/// <see cref="InsufficientBalanceException"/> (402), <see cref="PermissionDeniedException"/>
/// (403), <see cref="NotFoundException"/> (404), <see cref="ConflictException"/> (409),
/// <see cref="UnprocessableEntityException"/> (422), <see cref="RateLimitException"/> (429),
/// <see cref="InternalServerException"/> (5xx), and <see cref="ApiException"/> itself for any
/// other status.
/// </summary>
public class ApiException : NexaVoxaException
{
    internal ApiException(ApiErrorDetails details)
        : base(Format(details))
    {
        StatusCode = details.StatusCode;
        Code = details.Code;
        ApiMessage = details.Message;
        RequestId = details.RequestId;
        Errors = details.Errors;
        RawBody = details.RawBody;
        Body = details.Body;
        Headers = details.Headers;
    }

    /// <summary>The HTTP status, e.g. 404.</summary>
    public int StatusCode { get; }

    /// <summary>
    /// The API's machine-readable code, e.g. <c>not_found</c> or <c>insufficient_scope</c>.
    /// Stable: branch on it. Null only when the response did not carry the API's error envelope
    /// (a proxy's error page).
    /// </summary>
    public string? Code { get; }

    /// <summary>
    /// What went wrong, in plain words, as the API put it (<see cref="Exception.Message"/> adds the
    /// status, the code and the request id).
    /// </summary>
    public string ApiMessage { get; }

    /// <summary>The request's id (<c>req_...</c>). Quote it to support.</summary>
    public string? RequestId { get; }

    /// <summary>
    /// One entry per field or item at fault, for <c>validation_error</c>,
    /// <c>missing_variables</c> and <c>in_use</c>. Empty otherwise.
    /// </summary>
    public IReadOnlyList<ApiFieldError> Errors { get; }

    /// <summary>The response body as text.</summary>
    public string RawBody { get; }

    /// <summary>The parsed JSON body, or null when it was not JSON.</summary>
    public JsonElement? Body { get; }

    /// <summary>The response headers (names compared without regard to letter case).</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    internal static ApiException Create(ApiErrorDetails details) => details.StatusCode switch
    {
        400 => new BadRequestException(details),
        401 => new AuthenticationException(details),
        402 => new InsufficientBalanceException(details),
        403 => new PermissionDeniedException(details),
        404 => new NotFoundException(details),
        409 => new ConflictException(details),
        422 => new UnprocessableEntityException(details),
        429 => new RateLimitException(details),
        >= 500 => new InternalServerException(details),
        _ => new ApiException(details),
    };

    private static string Format(ApiErrorDetails details)
    {
        var status = details.Code is null
            ? details.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)
            : $"{details.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)} {details.Code}";
        var text = $"[{status}] {details.Message}";
        return details.RequestId is null ? text : $"{text} (request_id: {details.RequestId})";
    }
}

/// <summary>400: the request can't be used as sent (e.g. a <c>starting_after</c> that is not yours).</summary>
public sealed class BadRequestException : ApiException
{
    internal BadRequestException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>401: no API key, or a wrong, revoked or expired one.</summary>
public sealed class AuthenticationException : ApiException
{
    internal AuthenticationException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>402: the balance that pays for this is empty. Top up, then retry.</summary>
public sealed class InsufficientBalanceException : ApiException
{
    internal InsufficientBalanceException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>403: the key lacks the scope (<c>insufficient_scope</c>) or the account may not do this.</summary>
public sealed class PermissionDeniedException : ApiException
{
    internal PermissionDeniedException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>404: nothing with that id is yours.</summary>
public sealed class NotFoundException : ApiException
{
    internal NotFoundException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>
/// 409: the object is not in a state that allows this (<c>conflict</c>, <c>in_use</c>,
/// <c>call_not_live</c>, <c>recipient_opted_out</c>, ...). <see cref="ApiException.Code"/> says which.
/// </summary>
/// <remarks>
/// <c>idempotency_result_unknown</c> means an earlier request with the same Idempotency-Key started
/// and failed after it may have taken effect (a 500 or 502, or no answer), so the API ran nothing
/// this time. It is never retried: check whether the action happened, and if it did not, send it
/// again with a new key.
/// </remarks>
public sealed class ConflictException : ApiException
{
    internal ConflictException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>422: a field is missing or wrong. <see cref="ApiException.Errors"/> lists each one.</summary>
public sealed class UnprocessableEntityException : ApiException
{
    internal UnprocessableEntityException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>429: too many requests (<c>rate_limited</c>) or calls at once (<c>concurrency_limit</c>).</summary>
public sealed class RateLimitException : ApiException
{
    internal RateLimitException(ApiErrorDetails details)
        : base(details)
    {
        RetryAfter = details.RetryAfter;
    }

    /// <summary>How long the API asked to wait, from the <c>Retry-After</c> header, or null.</summary>
    public TimeSpan? RetryAfter { get; }
}

/// <summary>
/// 5xx: something failed on the API's side or at a provider it depends on. On a write (POST,
/// PATCH) it is thrown, not retried: the write may have been carried out, and the API does not
/// keep a 5xx under the Idempotency-Key.
/// </summary>
public sealed class InternalServerException : ApiException
{
    internal InternalServerException(ApiErrorDetails details)
        : base(details)
    {
    }
}

/// <summary>The API could not be reached, or the connection broke before an answer came.</summary>
public class ApiConnectionException : NexaVoxaException
{
    /// <summary>Creates the exception.</summary>
    public ApiConnectionException()
        : base("Connection error.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public ApiConnectionException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public ApiConnectionException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>The API did not answer within the timeout.</summary>
public sealed class ApiTimeoutException : ApiConnectionException
{
    /// <summary>Creates the exception.</summary>
    public ApiTimeoutException()
        : base("Request timed out.")
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public ApiTimeoutException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    /// <param name="message">What went wrong.</param>
    /// <param name="innerException">The cause.</param>
    public ApiTimeoutException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}

/// <summary>
/// The API answered with success, but the body is not what this version expects: a body that
/// is not JSON (a proxy's page), or a field of an unexpected type. The request itself went
/// through: do not simply send a write again.
/// </summary>
public sealed class ApiResponseValidationException : NexaVoxaException
{
    internal ApiResponseValidationException(
        string message,
        ApiResponse response,
        string rawBody,
        JsonElement? body,
        Exception? innerException)
        : base(Format(message, response), innerException)
    {
        ApiMessage = message;
        StatusCode = response.StatusCode;
        RequestId = response.RequestId;
        Headers = response.Headers;
        RawBody = rawBody;
        Body = body;
    }

    /// <summary>What does not match, without the status and request id.</summary>
    public string ApiMessage { get; }

    /// <summary>The HTTP status of the answer.</summary>
    public int StatusCode { get; }

    /// <summary>The <c>X-Request-Id</c> of the answer. Quote it to support.</summary>
    public string? RequestId { get; }

    /// <summary>The response headers.</summary>
    public IReadOnlyDictionary<string, string> Headers { get; }

    /// <summary>The response body as text.</summary>
    public string RawBody { get; }

    /// <summary>The parsed JSON body, or null when it was not JSON.</summary>
    public JsonElement? Body { get; }

    private static string Format(string message, ApiResponse response)
    {
        var text = $"[{response.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)}] {message}";
        return response.RequestId is null ? text : $"{text} (request_id: {response.RequestId})";
    }
}

/// <summary>
/// A webhook delivery's signature is missing, wrong or too old, or its body is not a NexaVoxa
/// event. Also thrown when the tolerance passed is negative.
/// </summary>
public sealed class WebhookVerificationException : NexaVoxaException
{
    /// <summary>Creates the exception.</summary>
    public WebhookVerificationException()
    {
    }

    /// <summary>Creates the exception with a message.</summary>
    /// <param name="message">What is wrong with the delivery.</param>
    public WebhookVerificationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception with a message and the exception that caused it.</summary>
    /// <param name="message">What is wrong with the delivery.</param>
    /// <param name="innerException">The cause.</param>
    public WebhookVerificationException(string message, Exception? innerException)
        : base(message, innerException)
    {
    }
}
