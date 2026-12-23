using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa;

// Building, sending, retrying and reading requests.
public sealed partial class NexaVoxaClient
{
    // An error answer that is not the API's JSON (a proxy's HTML page) is cut to this many
    // characters of text for the exception's message.
    private const int MaxErrorText = 200;

    // Only this much of such a page is searched for its text, so a huge or hostile page cannot
    // make the patterns below slow; each pattern also stops after RegexTimeoutMs.
    private const int MaxScannedErrorText = 16 * 1024;

    private const int RegexTimeoutMs = 100;

    private static readonly HashSet<string> ContentHeaders = new(StringComparer.OrdinalIgnoreCase)
    {
        "Allow",
        "Content-Disposition",
        "Content-Encoding",
        "Content-Language",
        "Content-Length",
        "Content-Location",
        "Content-MD5",
        "Content-Range",
        "Content-Type",
        "Expires",
        "Last-Modified",
    };

    private static readonly Regex ScriptOrStyle = new(
        @"<(script|style)\b.*?</\1\s*>",
        RegexOptions.IgnoreCase | RegexOptions.Singleline | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(RegexTimeoutMs));

    private static readonly Regex Tag = new("<[^>]*>", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(RegexTimeoutMs));

    private static readonly Regex Whitespace = new(@"\s+", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(RegexTimeoutMs));

    /// <summary>Sends a request and reads its answer as <typeparamref name="T"/>.</summary>
    internal Task<T> RequestAsync<T>(
        ApiRequest request,
        JsonTypeInfo<T> type,
        RequestOptions? options,
        CancellationToken cancellationToken)
        where T : NexaVoxaModel
    {
        // Prepared now: a bad argument throws where the method was called.
        var prepared = Prepare(request, options);
        return Send(prepared, type, cancellationToken);

        async Task<T> Send(PreparedRequest ready, JsonTypeInfo<T> info, CancellationToken token)
        {
            var raw = await SendAsync(ready, token).ConfigureAwait(false);
            return Parse(raw, info);
        }
    }

    /// <summary>Sends a request whose answer has no body worth reading (a delete).</summary>
    internal Task<ApiResponse> RequestEmptyAsync(
        ApiRequest request,
        RequestOptions? options,
        CancellationToken cancellationToken)
    {
        var prepared = Prepare(request, options);
        return Send(prepared, cancellationToken);

        async Task<ApiResponse> Send(PreparedRequest ready, CancellationToken token)
        {
            var raw = await SendAsync(ready, token).ConfigureAwait(false);
            return raw.Response;
        }
    }

    /// <summary>Fetches the first page of a list (from <paramref name="query"/>'s cursor).</summary>
    internal Task<Page<T>> PageAsync<T>(
        ApiRequest request,
        PageParams? query,
        JsonTypeInfo<T> type,
        RequestOptions? options,
        CancellationToken cancellationToken)
        where T : NexaVoxaModel
    {
        // Checked now, so a bad id fails where it was passed, not on a later page.
        HttpText.Path(request.Operation, request.PathParams);
        var filters = query is null
            ? new List<KeyValuePair<string, object?>>()
            : new List<KeyValuePair<string, object?>>(query.Query());

        Task<Page<T>> Fetch(string? startingAfter, CancellationToken token)
        {
            var pageQuery = new List<KeyValuePair<string, object?>>(filters);
            if (startingAfter is not null)
            {
                pageQuery.Add(new KeyValuePair<string, object?>("starting_after", startingAfter));
            }

            var pageRequest = new ApiRequest(request.Operation.Name)
            {
                PathParams = request.PathParams,
                Query = pageQuery,
            };
            return FetchPageAsync(pageRequest, type, options, (cursor, next) => Fetch(cursor, next), token);
        }

        return Fetch(query?.StartingAfterText, cancellationToken);
    }

    /// <summary>Every item of a list, page by page, fetched as the loop reaches it.</summary>
    internal IAsyncEnumerable<T> AutoPage<T>(
        ApiRequest request,
        PageParams? query,
        JsonTypeInfo<T> type,
        RequestOptions? options,
        CancellationToken cancellationToken)
        where T : NexaVoxaModel
    {
        // Checked now, not on the first MoveNextAsync, so a bad id fails where it was passed.
        HttpText.Path(request.Operation, request.PathParams);
        return Items(token => PageAsync(request, query, type, options, token), cancellationToken);
    }

    private static async IAsyncEnumerable<T> Items<T>(
        Func<CancellationToken, Task<Page<T>>> first,
        CancellationToken token,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken enumeratorToken = default)
        where T : NexaVoxaModel
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, enumeratorToken);
        var page = await first(linked.Token).ConfigureAwait(false);
        await foreach (var item in page.WithCancellation(linked.Token).ConfigureAwait(false))
        {
            yield return item;
        }
    }

    private Task<Page<T>> FetchPageAsync<T>(
        ApiRequest request,
        JsonTypeInfo<T> type,
        RequestOptions? options,
        Func<string, CancellationToken, Task<Page<T>>> fetchNext,
        CancellationToken cancellationToken)
        where T : NexaVoxaModel
    {
        var prepared = Prepare(request, options);
        return Send(prepared, cancellationToken);

        async Task<Page<T>> Send(PreparedRequest ready, CancellationToken token)
        {
            var raw = await SendAsync(ready, token).ConfigureAwait(false);
            return ParsePage(raw, type, request.Operation, fetchNext);
        }
    }

    // -- building ------------------------------------------------------------------------------

    internal static PreparedRequest Prepare(ApiRequest request, RequestOptions? options)
    {
        var operation = request.Operation;
        options ??= new RequestOptions();

        var path = HttpText.Path(operation, request.PathParams);

        var query = new List<KeyValuePair<string, object?>>();
        if (request.Query is not null)
        {
            foreach (var pair in request.Query)
            {
                HttpText.Put(query, pair.Key, pair.Value, StringComparison.Ordinal);
            }
        }

        if (options.ExtraQuery is not null)
        {
            foreach (var pair in options.ExtraQuery)
            {
                HttpText.Put(query, pair.Key, pair.Value, StringComparison.Ordinal);
            }
        }

        var content = request.Content;
        var contentType = request.ContentType;
        var extraBody = options.ExtraBody is { Count: > 0 } ? options.ExtraBody : null;
        if (extraBody is not null && content is not null)
        {
            throw new ArgumentException(
                $"ExtraBody can't be used with {operation.Member}: it sends a file, not JSON.",
                nameof(options));
        }

        if (request.Body is not null || extraBody is not null)
        {
            var fields = new List<KeyValuePair<string, object?>>();
            if (request.Body is not null)
            {
                fields.AddRange(request.Body);
            }

            if (extraBody is not null)
            {
                foreach (var pair in extraBody)
                {
                    HttpText.Put(fields, pair.Key, pair.Value, StringComparison.Ordinal);
                }
            }

            // Serialised once: every retry sends the same bytes, which the API's
            // Idempotency-Key check compares.
            content = Json.EncodeObject(fields);
            contentType = "application/json";
        }

        var headers = new List<KeyValuePair<string, string>>();
        if (request.Headers is not null)
        {
            foreach (var header in request.Headers)
            {
                HttpText.Put(headers, header.Key, header.Value, StringComparison.OrdinalIgnoreCase);
            }
        }

        if (operation.Idempotent)
        {
            var key = options.IdempotencyKey is null
                ? Guid.NewGuid().ToString()
                : HttpText.CheckIdempotencyKey(options.IdempotencyKey);
            HttpText.Put(headers, Constants.IdempotencyHeader, key, StringComparison.OrdinalIgnoreCase);
        }
        else if (options.IdempotencyKey is not null)
        {
            throw new ArgumentException(
                $"{operation.Member} ({operation.Method} {operation.Path}) does not take an Idempotency-Key.",
                nameof(options));
        }

        if (options.ExtraHeaders is not null)
        {
            foreach (var header in options.ExtraHeaders)
            {
                if (HttpText.IsIdempotencyHeader(header.Key))
                {
                    // One Idempotency-Key header, whatever the letter case it was given in.
                    HttpText.Put(
                        headers,
                        Constants.IdempotencyHeader,
                        HttpText.CheckIdempotencyKey(header.Value),
                        StringComparison.OrdinalIgnoreCase);
                }
                else
                {
                    HttpText.Put(headers, header.Key, header.Value, StringComparison.OrdinalIgnoreCase);
                }
            }
        }

        var timeout = options.Timeout is null ? (TimeSpan?)null : CheckTimeout(options.Timeout.Value, nameof(options.Timeout));
        var maxRetries = options.MaxRetries is null ? (int?)null : CheckMaxRetries(options.MaxRetries.Value, nameof(options.MaxRetries));
        var queryText = HttpText.Query(query);
        return new PreparedRequest(
            operation,
            path,
            queryText.Length > 0 ? path + "?" + queryText : path,
            content,
            contentType,
            headers,
            timeout,
            maxRetries);
    }

    private HttpRequestMessage BuildMessage(PreparedRequest prepared)
    {
        var message = new HttpRequestMessage(new HttpMethod(prepared.Operation.Method), new Uri(BaseUrl + prepared.PathAndQuery));

        // .NET Framework sends "Expect: 100-continue" on a POST or PATCH and waits for the
        // server before sending the body; the API never asks for that wait.
        message.Headers.ExpectContinue = false;
        if (prepared.Content is not null)
        {
            message.Content = new ByteArrayContent(prepared.Content);
        }

        var headers = new List<KeyValuePair<string, string>>
        {
            new("Accept", "application/json"),
            new("User-Agent", Constants.UserAgent),
        };
        if (prepared.Operation.Auth)
        {
            headers.Add(new KeyValuePair<string, string>("Authorization", "Bearer " + _apiKey));
        }

        foreach (var header in _defaultHeaders)
        {
            HttpText.Put(headers, header.Key, header.Value, StringComparison.OrdinalIgnoreCase);
        }

        if (prepared.ContentType is not null)
        {
            HttpText.Put(headers, "Content-Type", prepared.ContentType, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var header in prepared.Headers)
        {
            HttpText.Put(headers, header.Key, header.Value, StringComparison.OrdinalIgnoreCase);
        }

        foreach (var header in headers)
        {
            if (ContentHeaders.Contains(header.Key))
            {
                if (message.Content is not null)
                {
                    message.Content.Headers.Remove(header.Key);
                    message.Content.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }
            else
            {
                message.Headers.Remove(header.Key);
                message.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        return message;
    }

    // -- sending -------------------------------------------------------------------------------

    /// <summary>
    /// Sends a request, retrying by the policy, and returns its success answer. With
    /// <paramref name="stream"/>, a success answer's body is not read: it comes back open in
    /// <see cref="RawResponse.Open"/>, for the caller to read and dispose (an event stream).
    /// </summary>
    internal async Task<RawResponse> SendAsync(PreparedRequest prepared, CancellationToken cancellationToken, bool stream = false)
    {
        var maxRetries = prepared.MaxRetries ?? _maxRetries;
        var timeout = prepared.Timeout ?? _timeout;
        var kind = prepared.Operation.Kind;
        var retriesDone = 0;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            RawResponse? raw = null;
            Exception? failure = null;
            var timedOut = false;
            var neverSent = false;

            using (var message = BuildMessage(prepared))
            using (var attempt = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                if (timeout != Timeout.InfiniteTimeSpan)
                {
                    attempt.CancelAfter(timeout);
                }

                try
                {
                    raw = await SendOnceAsync(message, stream, attempt.Token).ConfigureAwait(false);
                }
                catch (Exception e) when (cancellationToken.IsCancellationRequested)
                {
                    throw new OperationCanceledException("The request was cancelled.", e, cancellationToken);
                }
                catch (Exception e) when (attempt.IsCancellationRequested || e is OperationCanceledException)
                {
                    // Our timeout fired (or the HttpClient's own Timeout did).
                    failure = e;
                    timedOut = true;
                }
                catch (Exception e) when (e is HttpRequestException or IOException)
                {
                    failure = e;
                    neverSent = NeverSent(e);
                }
            }

            if (raw is null)
            {
                if (retriesDone < maxRetries && RetryPolicy.ShouldRetryException(neverSent, kind, prepared.Replayable))
                {
                    await DelayAsync(RetryPolicy.RetryDelay(retriesDone, null, NextRandom(), UtcNow()), cancellationToken)
                        .ConfigureAwait(false);
                    retriesDone++;
                    continue;
                }

                throw timedOut
                    ? new ApiTimeoutException("Request timed out.", failure)
                    : new ApiConnectionException(
                        string.IsNullOrEmpty(failure!.Message) ? "Connection error." : failure.Message,
                        failure);
            }

            if (raw.StatusCode is >= 200 and < 300)
            {
                return raw;
            }

            raw.Headers.TryGetValue("Retry-After", out var retryAfter);
            if (retriesDone < maxRetries
                && RetryPolicy.ShouldRetryResponse(raw.StatusCode, RetryPolicy.ErrorCode(raw.Body), kind)
                && !RetryPolicy.RetryAfterTooLong(retryAfter, UtcNow()))
            {
                // A Retry-After longer than the client waits is raised at once, above.
                await DelayAsync(RetryPolicy.RetryDelay(retriesDone, retryAfter, NextRandom(), UtcNow()), cancellationToken)
                    .ConfigureAwait(false);
                retriesDone++;
                continue;
            }

            throw MakeStatusError(raw);
        }
    }

    private async Task<RawResponse> SendOnceAsync(HttpRequestMessage message, bool stream, CancellationToken token)
    {
        var response = await _http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, token)
            .ConfigureAwait(false);
        var handedOver = false;
        try
        {
            var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            AddHeaders(headers, response.Headers);
            if (response.Content is not null)
            {
                AddHeaders(headers, response.Content.Headers);
            }

            var readOnly = new ReadOnlyDictionary<string, string>(headers);
            var status = (int)response.StatusCode;
            if (stream && status is >= 200 and < 300 && response.Content is not null)
            {
                // An event stream: its body is read as it comes, by the caller.
                handedOver = true;
                return new RawResponse(
                    status,
                    readOnly,
                    Array.Empty<byte>(),
                    message.Method.Method,
                    message.RequestUri!.AbsolutePath,
                    new ApiResponse(status, readOnly),
                    response);
            }

            // The body is read inside the timeout too: a server that stalls mid-body times out.
            byte[] body;
            if (response.Content is null)
            {
                body = Array.Empty<byte>();
            }
            else
            {
#if NET5_0_OR_GREATER
                body = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
#else
                // .NET Framework's response stream ignores the token once the read has started, so a
                // stalled body is aborted by disposing the response.
                using (token.Register(state => ((HttpResponseMessage)state!).Dispose(), response))
                {
                    var content = await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
                    using var buffer = new MemoryStream();
                    await content.CopyToAsync(buffer, 81920, token).ConfigureAwait(false);
                    body = buffer.ToArray();
                }
#endif
            }

            return new RawResponse(
                status,
                readOnly,
                body,
                message.Method.Method,
                message.RequestUri!.AbsolutePath,
                new ApiResponse(status, readOnly));
        }
        finally
        {
            if (!handedOver)
            {
                response.Dispose();
            }
        }
    }

    private static void AddHeaders(Dictionary<string, string> into, System.Net.Http.Headers.HttpHeaders headers)
    {
        foreach (var header in headers)
        {
            var value = string.Join(", ", header.Value);
            into[header.Key] = into.TryGetValue(header.Key, out var existing) ? existing + ", " + value : value;
        }
    }

    /// <summary>Whether a failure happened before the request left: the connection was never made.</summary>
    internal static bool NeverSent(Exception error)
    {
#if NET8_0_OR_GREATER
        if (error is HttpRequestException { HttpRequestError: not HttpRequestError.Unknown } request)
        {
            return request.HttpRequestError is HttpRequestError.NameResolutionError
                or HttpRequestError.ConnectionError
                or HttpRequestError.SecureConnectionError
                or HttpRequestError.ProxyTunnelError;
        }
#endif

        if (error is HttpRequestException { InnerException: SocketException or System.Security.Authentication.AuthenticationException })
        {
            return true;
        }

        // .NET Framework: HttpClientHandler wraps the WebException that says why.
        if (error is HttpRequestException { InnerException: WebException web })
        {
            return web.Status is WebExceptionStatus.ConnectFailure
                or WebExceptionStatus.NameResolutionFailure
                or WebExceptionStatus.ProxyNameResolutionFailure
                or WebExceptionStatus.SecureChannelFailure
                or WebExceptionStatus.TrustFailure;
        }

        return false;
    }

    // -- reading -------------------------------------------------------------------------------

    private static T Parse<T>(RawResponse raw, JsonTypeInfo<T> type)
        where T : NexaVoxaModel
    {
        if (!Json.TryParse(raw.Body, out var document))
        {
            throw NotJson(raw);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(raw, $"Expected a JSON object from {raw.Path}, got {Json.KindName(root.ValueKind)}.", root, null);
            }

            T? model;
            try
            {
                model = root.Deserialize(type);
            }
            catch (JsonException e)
            {
                throw Invalid(raw, Mismatch(raw, typeof(T).Name, e), root, e);
            }

            if (model is null)
            {
                throw Invalid(raw, $"Expected a JSON object from {raw.Path}, got null.", root, null);
            }

            model.Response = raw.Response;
            return model;
        }
    }

    private static Page<T> ParsePage<T>(
        RawResponse raw,
        JsonTypeInfo<T> type,
        Operation operation,
        Func<string, CancellationToken, Task<Page<T>>> fetchNext)
        where T : NexaVoxaModel
    {
        if (!Json.TryParse(raw.Body, out var document))
        {
            throw NotJson(raw);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw Invalid(raw, "Expected a list object.", root, null);
            }

            // The list: the whole answer, or the field that holds it (a conversation's items).
            var list = root;
            if (operation.ListField is not null
                && (!root.TryGetProperty(operation.ListField, out list) || list.ValueKind != JsonValueKind.Object))
            {
                throw Invalid(raw, $"Expected an object with a list object in {operation.ListField}.", root, null);
            }

            var items = new List<T>();
            JsonElement last = default;
            if (list.TryGetProperty("data", out var data) && data.ValueKind != JsonValueKind.Null)
            {
                if (data.ValueKind != JsonValueKind.Array)
                {
                    throw Invalid(raw, "Expected a list object with a data array.", root, null);
                }

                foreach (var entry in data.EnumerateArray())
                {
                    T? item;
                    try
                    {
                        item = entry.Deserialize(type)
                            ?? throw new JsonException("Expected an object, got null.");
                    }
                    catch (JsonException e)
                    {
                        throw Invalid(raw, Mismatch(raw, $"a list of {typeof(T).Name}", e), root, e);
                    }

                    items.Add(item);
                    last = entry;
                }
            }

            var hasMore = list.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True;
            string? cursor = null;

            // The next page starts after the last item's id (or other field), or after the list's
            // own next_starting_after where that is a place in the list rather than an id.
            if (hasMore
                && items.Count > 0
                && (operation.Cursor is null ? list : last).TryGetProperty(operation.Cursor ?? "next_starting_after", out var value))
            {
                cursor = value.ValueKind switch
                {
                    JsonValueKind.String => value.GetString(),
                    JsonValueKind.Number => value.GetRawText(),
                    _ => null,
                };
            }

            return new Page<T>(items, hasMore, cursor, root.Clone(), raw.Response, fetchNext);
        }
    }

    private static ApiResponseValidationException NotJson(RawResponse raw)
    {
        raw.Headers.TryGetValue("Content-Type", out var contentType);
        var shown = contentType is null ? "none" : $"'{contentType}'";
        return new ApiResponseValidationException(
            $"The API answered {raw.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)} with a body that is not JSON (Content-Type: {shown}).",
            raw.Response,
            Json.Text(raw.Body),
            null,
            null);
    }

    private static ApiResponseValidationException Invalid(RawResponse raw, string message, JsonElement root, Exception? cause) =>
        new(message, raw.Response, Json.Text(raw.Body), root.Clone(), cause);

    private static string Mismatch(RawResponse raw, string what, JsonException error)
    {
        // System.Text.Json appends " Path: ... | LineNumber: ..." to its own messages; the path is
        // given apart.
        var message = error.Message;
        var cut = message.IndexOf(" Path: ", StringComparison.Ordinal);
        if (cut >= 0)
        {
            message = message.Substring(0, cut);
        }

        var where = error.Path is null or "$" ? message : $"{error.Path}: {message}";
        return $"The answer to {raw.Method} {raw.Path} does not match {what} ({where}). "
            + "Upgrade the library, or report it with the request id.";
    }

    private ApiException MakeStatusError(RawResponse raw)
    {
        JsonElement? body = null;
        string? code = null;
        string? message = null;
        string? requestId = null;
        var errors = new List<ApiFieldError>();
        if (Json.TryParse(raw.Body, out var document))
        {
            using (document)
            {
                var root = document.RootElement.Clone();
                body = root;
                if (root.ValueKind == JsonValueKind.Object)
                {
                    if (root.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
                    {
                        code = StringProperty(error, "code");
                        message = StringProperty(error, "message");
                        requestId = StringProperty(error, "request_id");
                        if (error.TryGetProperty("errors", out var list) && list.ValueKind == JsonValueKind.Array)
                        {
                            foreach (var entry in list.EnumerateArray())
                            {
                                if (entry.ValueKind == JsonValueKind.Object)
                                {
                                    errors.Add(new ApiFieldError(entry));
                                }
                            }
                        }
                    }

                    if (message is null && root.TryGetProperty("detail", out var detail) && detail.ValueKind == JsonValueKind.String)
                    {
                        message = detail.GetString();
                    }
                }
            }
        }

        var text = Json.Text(raw.Body);
        message ??= TextMessage(raw.StatusCode, text);
        if (string.IsNullOrEmpty(requestId))
        {
            requestId = raw.Response.RequestId;
        }

        raw.Headers.TryGetValue("Retry-After", out var retryAfter);
        return ApiException.Create(new ApiErrorDetails(
            raw.StatusCode,
            string.IsNullOrEmpty(code) ? null : code,
            message,
            requestId,
            errors,
            text,
            body,
            raw.Headers,
            RetryPolicy.ParseRetryAfter(retryAfter, UtcNow())));
    }

    private static string? StringProperty(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    /// <summary><c>HTTP &lt;status&gt;</c> plus the start of a non-JSON body's text, tags stripped.</summary>
    internal static string TextMessage(int status, string text)
    {
        var statusText = status.ToString(System.Globalization.CultureInfo.InvariantCulture);
        if (text.Length > MaxScannedErrorText)
        {
            text = Cut(text, MaxScannedErrorText);
        }

        try
        {
            text = ScriptOrStyle.Replace(text, " ");
            text = Tag.Replace(text, " ");
            text = Whitespace.Replace(WebUtility.HtmlDecode(text), " ").Trim();
        }
        catch (RegexMatchTimeoutException)
        {
            // The status alone; the whole body is still on the exception.
            return $"HTTP {statusText}";
        }

        if (text.Length > MaxErrorText)
        {
            text = Cut(text, MaxErrorText).TrimEnd();
        }

        return text.Length > 0 ? $"HTTP {statusText}: {text}" : $"HTTP {statusText}";
    }

    // The first `length` characters, without leaving half of a surrogate pair at the end.
    private static string Cut(string text, int length)
    {
        if (char.IsHighSurrogate(text[length - 1]))
        {
            length--;
        }

        return text.Substring(0, length);
    }
}
