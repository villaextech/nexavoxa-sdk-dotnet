using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>A request the fake handler received, read whole.</summary>
public sealed class RecordedRequest
{
    public RecordedRequest(string method, Uri uri, Dictionary<string, string> headers, byte[]? body)
    {
        Method = method;
        Uri = uri;
        Headers = headers;
        Body = body;
    }

    public string Method { get; }

    public Uri Uri { get; }

    /// <summary>The request and content headers, names compared without regard to letter case.</summary>
    public Dictionary<string, string> Headers { get; }

    public byte[]? Body { get; }

    public string? BodyText => Body is null ? null : Encoding.UTF8.GetString(Body);

    public string PathAndQuery => Uri.PathAndQuery;

    public string? Header(string name) => Headers.TryGetValue(name, out var value) ? value : null;
}

/// <summary>An <see cref="HttpMessageHandler"/> that answers from a queue and records what it got.</summary>
public sealed class FakeHandler : HttpMessageHandler
{
    private readonly Queue<Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>> _answers = new();
    private readonly object _lock = new();

    public List<RecordedRequest> Requests { get; } = new();

    /// <summary>Answers every request with this when the queue is empty (null: fail the test).</summary>
    public Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>>? Fallback { get; set; }

    public FakeHandler Enqueue(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer)
    {
        lock (_lock)
        {
            _answers.Enqueue(answer);
        }

        return this;
    }

    public FakeHandler Json(int status, string json, params (string Name, string Value)[] headers) =>
        Enqueue((_, _) => Task.FromResult(Responses.Json(status, json, headers)));

    public FakeHandler Text(int status, string text, string contentType = "text/html", params (string Name, string Value)[] headers) =>
        Enqueue((_, _) => Task.FromResult(Responses.Text(status, text, contentType, headers)));

    public FakeHandler Empty(int status = 204, params (string Name, string Value)[] headers) =>
        Enqueue((_, _) => Task.FromResult(Responses.Empty(status, headers)));

    public FakeHandler Throw(Exception error) =>
        Enqueue((_, _) => Task.FromException<HttpResponseMessage>(error));

    /// <summary>A connection that could not be made: the request never left.</summary>
    public FakeHandler Refused() => Throw(new HttpRequestException("refused", new SocketException(10061)));

    /// <summary>A connection that broke after the request was sent.</summary>
    public FakeHandler Dropped() => Throw(new HttpRequestException("dropped", new IOException("reset")));

    /// <summary>Never answers: waits until the request is cancelled.</summary>
    public FakeHandler Hang() =>
        Enqueue(async (_, token) =>
        {
            await Task.Delay(Timeout.Infinite, token).ConfigureAwait(false);
            throw new InvalidOperationException("unreachable");
        });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var header in request.Headers)
        {
            headers[header.Key] = string.Join(", ", header.Value);
        }

        byte[]? body = null;
        if (request.Content is not null)
        {
            // Computed on first read: what the transport would send as Content-Length.
            _ = request.Content.Headers.ContentLength;
            foreach (var header in request.Content.Headers)
            {
                headers[header.Key] = string.Join(", ", header.Value);
            }

            body = await request.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
        }

        Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> answer;
        lock (_lock)
        {
            Requests.Add(new RecordedRequest(request.Method.Method, request.RequestUri!, headers, body));
            if (_answers.Count > 0)
            {
                answer = _answers.Dequeue();
            }
            else
            {
                answer = Fallback ?? throw new InvalidOperationException(
                    $"No answer queued for {request.Method} {request.RequestUri}.");
            }
        }

        var response = await answer(request, cancellationToken).ConfigureAwait(false);
        response.RequestMessage = request;
        return response;
    }
}

public static class Responses
{
    public static HttpResponseMessage Json(int status, string json, params (string Name, string Value)[] headers)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(json)),
        };
        response.Content.Headers.TryAddWithoutValidation("Content-Type", "application/json");
        AddHeaders(response, headers);
        return response;
    }

    public static HttpResponseMessage Text(int status, string text, string contentType, params (string Name, string Value)[] headers)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(text)),
        };
        response.Content.Headers.TryAddWithoutValidation("Content-Type", contentType);
        AddHeaders(response, headers);
        return response;
    }

    public static HttpResponseMessage Empty(int status, params (string Name, string Value)[] headers)
    {
        var response = new HttpResponseMessage((HttpStatusCode)status) { Content = new ByteArrayContent(Array.Empty<byte>()) };
        AddHeaders(response, headers);
        return response;
    }

    public static HttpResponseMessage Error(int status, string code, string message, string? requestId = "req_1") =>
        Json(
            status,
            "{\"error\":{\"code\":\"" + code + "\",\"message\":\"" + message + "\""
            + (requestId is null ? string.Empty : ",\"request_id\":\"" + requestId + "\"") + "}}");

    private static void AddHeaders(HttpResponseMessage response, (string Name, string Value)[] headers)
    {
        foreach (var (name, value) in headers)
        {
            if (!response.Headers.TryAddWithoutValidation(name, value))
            {
                response.Content.Headers.TryAddWithoutValidation(name, value);
            }
        }
    }
}

/// <summary>A client wired to a fake handler, with no real waiting and no jitter.</summary>
public sealed class TestClient : IDisposable
{
    public const string ApiKey = "nxa_test_abcdefghijklmnopqrstuvwxyz";

    public TestClient(Action<NexaVoxaClientOptions>? configure = null)
    {
        Handler = new FakeHandler();
        Http = new HttpClient(Handler) { Timeout = Timeout.InfiniteTimeSpan };
        var options = new NexaVoxaClientOptions { ApiKey = ApiKey, BaseUrl = "https://api.example.test" };
        configure?.Invoke(options);
        Client = new NexaVoxaClient(options, Http);
        Client.DelayAsync = (delay, token) =>
        {
            lock (Delays)
            {
                Delays.Add(delay);
            }

            token.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        };
        Client.NextRandom = () => 0;
        Client.UtcNow = () => Now;
    }

    public static DateTimeOffset Now { get; } = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    public FakeHandler Handler { get; }

    public HttpClient Http { get; }

    public NexaVoxaClient Client { get; }

    public List<TimeSpan> Delays { get; } = new();

    public List<RecordedRequest> Requests => Handler.Requests;

    public RecordedRequest Single => Assert.Single(Handler.Requests);

    public void Dispose()
    {
        Client.Dispose();
        Http.Dispose();
        Handler.Dispose();
    }
}

public static class Paths
{
    /// <summary>A file copied next to the tests (spec/openapi.json, fixtures/webhook-vectors.json).</summary>
    public static string File(string relative) =>
        Path.Combine(AppContext.BaseDirectory, relative.Replace('/', Path.DirectorySeparatorChar));
}

public static class Bytes
{
    public static int IndexOf(byte[] haystack, byte[] needle)
    {
        for (var i = 0; i <= haystack.Length - needle.Length; i++)
        {
            if (haystack.Skip(i).Take(needle.Length).SequenceEqual(needle))
            {
                return i;
            }
        }

        return -1;
    }
}

public static class Messages
{
    /// <summary>An exception's message without the parameter name .NET adds (in either form).</summary>
    public static string Plain(Exception error)
    {
        var message = error.Message;
        foreach (var marker in new[] { " (Parameter '", "\r\nParameter name:", "\nParameter name:" })
        {
            var cut = message.IndexOf(marker, StringComparison.Ordinal);
            if (cut >= 0)
            {
                message = message.Substring(0, cut);
            }
        }

        return message;
    }
}
