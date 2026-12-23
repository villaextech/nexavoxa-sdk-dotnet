using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

public class RetryTests
{
    private const string AgentJson = "{\"id\":1,\"object\":\"agent\"}";
    private const string CallJson = "{\"id\":\"call_1\",\"object\":\"call\"}";
    private const string WebCallJson = "{\"id\":\"call_2\",\"object\":\"web_call\"}";

    public enum Kind
    {
        Read,
        Write,
        BrowserWrite,
    }

    // Every status the policy names, for every kind: retried or raised at once.
    public static TheoryData<Kind, int, bool> StatusMatrix()
    {
        var data = new TheoryData<Kind, int, bool>();
        var statuses = new[] { 400, 401, 402, 403, 404, 408, 409, 422, 429, 500, 502, 503, 504 };
        var read = new HashSet<int> { 408, 429, 500, 502, 503, 504 };
        var write = new HashSet<int> { 429, 503 };
        var browser = new HashSet<int> { 429 };
        foreach (var status in statuses)
        {
            data.Add(Kind.Read, status, read.Contains(status));
            data.Add(Kind.Write, status, write.Contains(status));
            data.Add(Kind.BrowserWrite, status, browser.Contains(status));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(StatusMatrix))]
    public async Task Statuses_are_retried_by_the_policy(Kind kind, int status, bool retried)
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(status, "some_error", "Nope.")));
        t.Handler.Json(200, kind == Kind.Read ? AgentJson : kind == Kind.Write ? CallJson : WebCallJson);

        var call = Send(t.Client, kind);
        if (retried)
        {
            await call;
            Assert.Equal(2, t.Requests.Count);
            Assert.Single(t.Delays);
        }
        else
        {
            var error = await Assert.ThrowsAnyAsync<ApiException>(() => call);
            Assert.Equal(status, error.StatusCode);
            Assert.Single(t.Requests);
            Assert.Empty(t.Delays);
        }
    }

    [Fact]
    public async Task A_read_gives_up_after_max_retries_with_the_last_error()
    {
        using var t = new TestClient();
        for (var i = 0; i < 3; i++)
        {
            t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(503, "unavailable", "Down " + i)));
        }

        var error = await Assert.ThrowsAsync<InternalServerException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal(3, t.Requests.Count);
        Assert.Equal("unavailable", error.Code);

        // Backoff: 0.5 s, then 1 s (no jitter in tests).
        Assert.Equal(new[] { TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1) }, t.Delays);
    }

    [Fact]
    public async Task Max_retries_comes_from_the_client_and_the_request()
    {
        using var none = new TestClient(o => o.MaxRetries = 0);
        none.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(503, "unavailable", "Down")));
        await Assert.ThrowsAsync<InternalServerException>(() => none.Client.Agents.GetAsync(1));
        Assert.Single(none.Requests);

        using var more = new TestClient();
        for (var i = 0; i < 5; i++)
        {
            more.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(503, "unavailable", "Down")));
        }

        more.Handler.Json(200, AgentJson);
        await more.Client.Agents.GetAsync(1, new RequestOptions { MaxRetries = 5 });
        Assert.Equal(6, more.Requests.Count);
        Assert.Equal(TimeSpan.FromSeconds(8), more.Delays.Last()); // capped
    }

    [Fact]
    public async Task A_409_idempotency_in_progress_is_retried_but_another_409_is_not()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "idempotency_in_progress", "Still running.")));
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(NewCall());
        Assert.Equal(2, t.Requests.Count);

        using var other = new TestClient();
        other.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "conflict", "No.")));
        var error = await Assert.ThrowsAsync<ConflictException>(() => other.Client.Calls.CreateAsync(NewCall()));
        Assert.Equal("conflict", error.Code);
        Assert.Single(other.Requests);
    }

    [Fact]
    public async Task A_409_idempotency_result_unknown_is_never_retried_and_says_its_code()
    {
        // The first try with this key may have taken effect: the caller checks, then sends again
        // with a new key. Retrying with the same key would only get the same 409.
        using var t = new TestClient(o => o.MaxRetries = 5);
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "idempotency_result_unknown", "Check, then use a new key.")));
        var error = await Assert.ThrowsAsync<ConflictException>(
            () => t.Client.Messages.SendAsync(new MessageSendParams { To = "+14155550123", Body = "Hi" }, new RequestOptions { IdempotencyKey = "key-1" }));
        Assert.Equal("idempotency_result_unknown", error.Code);
        Assert.Equal(409, error.StatusCode);
        Assert.Equal("key-1", Assert.Single(t.Requests).Header("Idempotency-Key"));
        Assert.Empty(t.Delays);

        // The same on a live call control.
        using var other = new TestClient(o => o.MaxRetries = 5);
        other.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "idempotency_result_unknown", "Check.")));
        var again = await Assert.ThrowsAsync<ConflictException>(() => other.Client.Calls.EndAsync("call_1"));
        Assert.Equal("idempotency_result_unknown", again.Code);
        Assert.Single(other.Requests);
    }

    [Fact]
    public async Task A_409_idempotency_in_progress_is_retried_whatever_the_body_size()
    {
        // As the Python library: the API sent the 409 before acting, whatever the size.
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "idempotency_in_progress", "Still running.")));
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(NewCall(), Padded(Constants.MaxIdempotentBodyBytes + 10));
        Assert.Equal(2, t.Requests.Count);
    }

    public static TheoryData<Kind, string, bool> FailureMatrix() => new()
    {
        { Kind.Read, "refused", true },
        { Kind.Read, "dropped", true },
        { Kind.Read, "timeout", true },
        { Kind.Write, "refused", true },
        { Kind.Write, "dropped", true },
        { Kind.Write, "timeout", true },
        { Kind.BrowserWrite, "refused", true },
        { Kind.BrowserWrite, "dropped", false },
        { Kind.BrowserWrite, "timeout", false },
    };

    [Theory]
    [MemberData(nameof(FailureMatrix))]
    public async Task Failures_without_an_answer_are_retried_by_the_policy(Kind kind, string failure, bool retried)
    {
        using var t = new TestClient();
        Fail(t.Handler, failure);
        t.Handler.Json(200, kind == Kind.Read ? AgentJson : kind == Kind.Write ? CallJson : WebCallJson);
        var options = new RequestOptions { Timeout = TimeSpan.FromMilliseconds(100) };

        var call = Send(t.Client, kind, options);
        if (retried)
        {
            await call;
            Assert.Equal(2, t.Requests.Count);
        }
        else
        {
            var error = await Assert.ThrowsAnyAsync<ApiConnectionException>(() => call);
            Assert.Equal(failure == "timeout", error is ApiTimeoutException);
            Assert.Single(t.Requests);
        }
    }

    [Theory]
    [InlineData("dropped", 0, true)]
    [InlineData("dropped", 1, false)]
    [InlineData("timeout", 0, true)]
    [InlineData("timeout", 1, false)]
    [InlineData("refused", 1, true)]
    public async Task A_write_is_replayed_after_a_lost_answer_only_up_to_1_MiB(string failure, int overLimit, bool retried)
    {
        using var t = new TestClient();
        Fail(t.Handler, failure);
        t.Handler.Json(200, CallJson);
        var options = Padded(Constants.MaxIdempotentBodyBytes + overLimit);
        options.Timeout = TimeSpan.FromMilliseconds(100);

        var call = t.Client.Calls.CreateAsync(NewCall(), options);
        if (retried)
        {
            await call;
            Assert.Equal(2, t.Requests.Count);
        }
        else
        {
            await Assert.ThrowsAnyAsync<ApiConnectionException>(() => call);
            Assert.Single(t.Requests);
        }

        Assert.Equal(Constants.MaxIdempotentBodyBytes + overLimit, t.Requests[0].Body!.Length);
    }

    [Fact]
    public async Task Every_retry_sends_the_same_key_and_the_same_bytes()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(429, "rate_limited", "Slow down.")));
        t.Handler.Dropped();
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(NewCall());

        Assert.Equal(3, t.Requests.Count);
        var keys = t.Requests.Select(r => r.Header("Idempotency-Key")).Distinct().ToList();
        Assert.Single(keys);
        Assert.True(Guid.TryParse(keys[0], out _));
        Assert.All(t.Requests, r => Assert.Equal(t.Requests[0].Body, r.Body));
    }

    [Fact]
    public async Task Retry_after_in_seconds_wins_over_backoff()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(WithHeader(Responses.Error(429, "rate_limited", "Slow down."), "Retry-After", "3")));
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(1);
        Assert.Equal(new[] { TimeSpan.FromSeconds(3) }, t.Delays);
    }

    [Fact]
    public async Task Retry_after_as_an_http_date()
    {
        using var t = new TestClient();
        var when = TestClient.Now.AddSeconds(10).ToString("r", System.Globalization.CultureInfo.InvariantCulture);
        t.Handler.Enqueue((_, _) => Task.FromResult(WithHeader(Responses.Error(503, "unavailable", "Down."), "Retry-After", when)));
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(1);
        Assert.Equal(new[] { TimeSpan.FromSeconds(10) }, t.Delays);
    }

    [Theory]
    [InlineData("Wed, 21 Oct 2015 07:28:00 GMT")]
    [InlineData("-5")]
    [InlineData("NaN")]
    public async Task Retry_after_in_the_past_or_negative_is_no_wait(string value)
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(WithHeader(Responses.Error(503, "unavailable", "Down."), "Retry-After", value)));
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(1);
        Assert.Equal(new[] { TimeSpan.Zero }, t.Delays);
    }

    [Fact]
    public async Task Retry_after_of_60_seconds_is_waited_for()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(WithHeader(Responses.Error(429, "rate_limited", "Slow down."), "Retry-After", "60")));
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(1);
        Assert.Equal(new[] { TimeSpan.FromSeconds(60) }, t.Delays);
    }

    [Fact]
    public async Task Retry_after_over_60_seconds_raises_at_once_with_the_wait()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(WithHeader(Responses.Error(429, "rate_limited", "Slow down."), "Retry-After", "61")));
        var error = await Assert.ThrowsAsync<RateLimitException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal(TimeSpan.FromSeconds(61), error.RetryAfter);
        Assert.Single(t.Requests);
        Assert.Empty(t.Delays);
    }

    [Fact]
    public void Backoff_grows_is_capped_and_jittered_down_by_at_most_a_quarter()
    {
        var now = TestClient.Now;
        Assert.Equal(TimeSpan.FromSeconds(0.5), RetryPolicy.RetryDelay(0, null, 0, now));
        Assert.Equal(TimeSpan.FromSeconds(1), RetryPolicy.RetryDelay(1, null, 0, now));
        Assert.Equal(TimeSpan.FromSeconds(4), RetryPolicy.RetryDelay(3, null, 0, now));
        Assert.Equal(TimeSpan.FromSeconds(8), RetryPolicy.RetryDelay(4, null, 0, now));
        Assert.Equal(TimeSpan.FromSeconds(8), RetryPolicy.RetryDelay(30, null, 0, now));
        Assert.Equal(TimeSpan.FromSeconds(0.375), RetryPolicy.RetryDelay(0, null, 1, now));
        Assert.Equal(TimeSpan.FromSeconds(6), RetryPolicy.RetryDelay(4, null, 1, now));
        Assert.Equal(TimeSpan.FromSeconds(60), RetryPolicy.RetryDelay(0, "600", 0, now));
        Assert.Null(RetryPolicy.ParseRetryAfter("soon", now));
        Assert.Null(RetryPolicy.ParseRetryAfter(null, now));
        Assert.Equal(TimeSpan.FromSeconds(1.5), RetryPolicy.ParseRetryAfter(" 1.5 ", now));
        Assert.True(RetryPolicy.RetryAfterTooLong("1e300", now));
    }

    [Fact]
    public async Task Cancelling_during_the_backoff_is_an_operation_canceled_exception()
    {
        using var t = new TestClient();
        using var cts = new CancellationTokenSource();
        t.Client.DelayAsync = (delay, token) =>
        {
            cts.Cancel();
            return Task.Delay(TimeSpan.FromSeconds(30), token);
        };
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(503, "unavailable", "Down.")));

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Agents.GetAsync(1, null, cts.Token));
        Assert.IsNotType<ApiTimeoutException>(error);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Cancelling_mid_request_is_an_operation_canceled_exception_not_a_timeout()
    {
        using var t = new TestClient();
        t.Handler.Hang();
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        var error = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Calls.CreateAsync(NewCall(), null, cts.Token));
        Assert.Equal(cts.Token, error.CancellationToken);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task An_already_cancelled_token_sends_nothing()
    {
        using var t = new TestClient();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => t.Client.Agents.GetAsync(1, null, cts.Token));
        Assert.Empty(t.Requests);
    }

    [Fact]
    public async Task A_timeout_is_an_api_timeout_exception_after_the_retries()
    {
        using var t = new TestClient(o => o.Timeout = TimeSpan.FromMilliseconds(50));
        t.Handler.Hang().Hang().Hang();
        var error = await Assert.ThrowsAsync<ApiTimeoutException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("Request timed out.", error.Message);
        Assert.Equal(3, t.Requests.Count);
    }

    [Fact]
    public async Task A_timeout_of_zero_times_out_at_once()
    {
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Hang();
        await Assert.ThrowsAsync<ApiTimeoutException>(() => t.Client.Agents.GetAsync(1, new RequestOptions { Timeout = TimeSpan.Zero }));
    }

    [Fact]
    public async Task A_body_that_stalls_times_out()
    {
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Enqueue((_, _) =>
        {
            var response = new HttpResponseMessage(System.Net.HttpStatusCode.OK)
            {
                Content = new StreamContent(new StallingStream()),
            };
            return Task.FromResult(response);
        });

        await Assert.ThrowsAsync<ApiTimeoutException>(
            () => t.Client.Agents.GetAsync(1, new RequestOptions { Timeout = TimeSpan.FromMilliseconds(100) }));
    }

    [Fact]
    public async Task The_http_clients_own_timeout_is_an_api_timeout_exception()
    {
        using var handler = new FakeHandler();
        handler.Hang();
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(50) };
        using var client = new NexaVoxaClient(
            new NexaVoxaClientOptions { ApiKey = TestClient.ApiKey, BaseUrl = "https://api.example.test", MaxRetries = 0 },
            http);
        await Assert.ThrowsAsync<ApiTimeoutException>(() => client.Agents.GetAsync(1));
    }

    [Fact]
    public async Task A_connection_error_carries_its_cause()
    {
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Refused();
        var error = await Assert.ThrowsAsync<ApiConnectionException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("refused", error.Message);
        Assert.IsType<HttpRequestException>(error.InnerException);
    }

    [Fact]
    public void Never_sent_is_told_from_maybe_sent()
    {
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.Net.Sockets.SocketException(10061))));
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.Security.Authentication.AuthenticationException("tls"))));
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.Net.WebException("x", System.Net.WebExceptionStatus.ConnectFailure))));
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.Net.WebException("x", System.Net.WebExceptionStatus.NameResolutionFailure))));
        Assert.False(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.Net.WebException("x", System.Net.WebExceptionStatus.ReceiveFailure))));
        Assert.False(NexaVoxaClient.NeverSent(new HttpRequestException("x", new System.IO.IOException("reset"))));
        Assert.False(NexaVoxaClient.NeverSent(new HttpRequestException("x")));
        Assert.False(NexaVoxaClient.NeverSent(new System.IO.IOException("x")));
#if NET8_0_OR_GREATER
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException(HttpRequestError.ConnectionError, "x")));
        Assert.True(NexaVoxaClient.NeverSent(new HttpRequestException(HttpRequestError.NameResolutionError, "x")));
        Assert.False(NexaVoxaClient.NeverSent(new HttpRequestException(HttpRequestError.ResponseEnded, "x", new System.Net.Sockets.SocketException(10054))));
#endif
    }

    internal static CallCreateParams NewCall() => new() { AgentId = 1, To = "+14155550100" };

    /// <summary>Options whose ExtraBody pads a CallCreateParams body to exactly <paramref name="size"/> bytes.</summary>
    internal static RequestOptions Padded(int size)
    {
        var empty = Json.EncodeObject(NewCall().FieldsWith(("pad", string.Empty))).Length;
        return new RequestOptions
        {
            ExtraBody = new Dictionary<string, object?> { ["pad"] = new string('a', size - empty) },
        };
    }

    private static Task Send(NexaVoxaClient client, Kind kind, RequestOptions? options = null) => kind switch
    {
        Kind.Read => client.Agents.GetAsync(1, options),
        Kind.Write => client.Calls.CreateAsync(NewCall(), options),
        _ => client.Calls.CreateBrowserAsync(new BrowserCallCreateParams { PublicKey = "pk_1" }, options),
    };

    private static void Fail(FakeHandler handler, string failure)
    {
        switch (failure)
        {
            case "refused":
                handler.Refused();
                break;
            case "dropped":
                handler.Dropped();
                break;
            default:
                handler.Hang();
                break;
        }
    }

    private static HttpResponseMessage WithHeader(HttpResponseMessage response, string name, string value)
    {
        response.Headers.TryAddWithoutValidation(name, value);
        return response;
    }

    /// <summary>A body that never ends: reads wait until cancelled.</summary>
    private sealed class StallingStream : System.IO.Stream
    {
        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) =>
            throw new NotSupportedException("Only asynchronous reads are expected.");

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken).ConfigureAwait(false);
            return 0;
        }

        public override long Seek(long offset, System.IO.SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    }
}

internal static class ParamsExtensions
{
    public static IEnumerable<KeyValuePair<string, object?>> FieldsWith(this ApiParams body, params (string Name, object? Value)[] extra) =>
        body.Fields.Concat(extra.Select(e => new KeyValuePair<string, object?>(e.Name, e.Value)));
}
