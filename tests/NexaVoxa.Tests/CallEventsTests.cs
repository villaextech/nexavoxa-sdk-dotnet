using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary><c>Calls.StreamEventsAsync</c>: reading a live call's <c>text/event-stream</c>.</summary>
public class CallEventsTests
{
    private static string Event(string? id, string type, string data = "{}") =>
        (id is null ? string.Empty : "id: " + id + "\n")
        + "event: " + type + "\n"
        + "data: {\"id\":" + (id is null ? "null" : "\"" + id + "\"") + ",\"object\":\"event\",\"event\":\"" + type
        + "\",\"call_id\":\"call_1\",\"created_at\":\"2026-12-01T12:00:00Z\",\"data\":" + data + "}\n\n";

    private static HttpResponseMessage Stream(ScriptedStream body, params (string Name, string Value)[] headers)
    {
        var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StreamContent(body) };
        response.Content.Headers.TryAddWithoutValidation("Content-Type", "text/event-stream; charset=utf-8");
        foreach (var (name, value) in headers)
        {
            response.Headers.TryAddWithoutValidation(name, value);
        }

        return response;
    }

    private static async Task<List<CallEvent>> All(IAsyncEnumerable<CallEvent> events)
    {
        var all = new List<CallEvent>();
        await foreach (var item in events)
        {
            all.Add(item);
        }

        return all;
    }

    [Fact]
    public async Task Events_are_read_until_call_ended()
    {
        using var t = new TestClient();
        var body = "\uFEFF: keep-alive\n\n"
            + Event(null, CallEventType.CallStatus, "{\"status\":\"queued\"}")
            + Event("1-0", CallEventType.Transcript, "{\"segment_id\":\"s1\",\"role\":\"user\",\"text\":\"Hello\",\"final\":true}").Replace("\n", "\r\n")
            + "id: 2-0\nevent: agent.state\ndata: {\"id\":\"2-0\",\"object\":\"event\",\n"
            + "data: \"event\":\"agent.state\",\"call_id\":\"call_1\",\"data\":{\"state\":\"speaking\"}}\n\n"
            + Event("3-0", "something.new")
            + Event(null, CallEventType.CallEnded, "{\"status\":\"completed\"}")
            + Event("4-0", "after.the.end");
        t.Handler.Text(200, body, "text/event-stream", ("X-Request-Id", "req_ev"));

        var events = await All(t.Client.Calls.StreamEventsAsync("call_1"));

        Assert.Equal(
            new[] { "call.status", "transcript", "agent.state", "something.new", "call.ended" },
            events.Select(e => e.Event));
        Assert.Null(events[0].Id);
        Assert.Equal("queued", events[0].Data!["status"].GetString());
        Assert.Equal("1-0", events[1].Id);
        Assert.Equal("Hello", events[1].Data!["text"].GetString());
        Assert.True(events[1].Data!["final"].GetBoolean());
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero), events[1].CreatedAt);
        Assert.Equal("speaking", events[2].Data!["state"].GetString());
        Assert.Equal("call_1", events[4].CallId);
        Assert.All(events, e => Assert.Equal("req_ev", e.Response!.RequestId));

        var request = t.Single;
        Assert.Equal("GET", request.Method);
        Assert.Equal("/v1/calls/call_1/events", request.PathAndQuery);
        Assert.Equal("text/event-stream", request.Header("Accept"));
        Assert.Null(request.Header("Last-Event-ID"));
        Assert.Null(request.Header("Idempotency-Key"));
    }

    [Fact]
    public async Task The_event_type_fills_a_body_without_one()
    {
        using var t = new TestClient();
        t.Handler.Text(200, "event: call.ended\ndata: {\"call_id\":\"call_1\"}\n\n", "text/event-stream");
        var only = Assert.Single(await All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Equal("call.ended", only.Event);
    }

    [Fact]
    public async Task A_stream_that_closes_before_call_ended_reconnects_after_the_last_event()
    {
        using var t = new TestClient();
        t.Handler.Text(200, Event("1-0", "transcript") + Event("2-0", "agent.state"), "text/event-stream")
            .Text(200, Event("3-0", "transcript") + Event(null, "call.ended"), "text/event-stream");

        var events = await All(t.Client.Calls.StreamEventsAsync("call_1"));

        Assert.Equal(new[] { "1-0", "2-0", "3-0", null }, events.Select(e => e.Id));
        Assert.Equal(2, t.Requests.Count);
        Assert.Null(t.Requests[0].Header("Last-Event-ID"));
        Assert.Equal("2-0", t.Requests[1].Header("Last-Event-ID"));
        Assert.Equal("text/event-stream", t.Requests[1].Header("Accept"));
        Assert.Equal(new[] { TimeSpan.FromSeconds(0.5) }, t.Delays);
    }

    [Fact]
    public async Task A_dropped_connection_reconnects_after_the_last_event()
    {
        using var t = new TestClient();
        var dropping = new ScriptedStream(ScriptedStream.End.Drop, Event("1-0", "transcript"));
        t.Handler.Enqueue((_, _) => Task.FromResult(Stream(dropping)))
            .Text(200, Event(null, "call.ended"), "text/event-stream");

        var events = await All(t.Client.Calls.StreamEventsAsync("call_1"));

        Assert.Equal(new[] { "transcript", "call.ended" }, events.Select(e => e.Event));
        Assert.Equal("1-0", t.Requests[1].Header("Last-Event-ID"));
        Assert.True(dropping.IsDisposed);
    }

    [Fact]
    public async Task Reconnecting_to_a_call_that_is_over_ends_the_stream()
    {
        using var t = new TestClient();
        t.Handler.Text(200, Event("1-0", "transcript"), "text/event-stream")
            .Enqueue((_, _) => Task.FromResult(Responses.Error(409, "call_not_live", "The call is over.")));

        var events = await All(t.Client.Calls.StreamEventsAsync("call_1"));

        Assert.Equal("1-0", Assert.Single(events).Id);
        Assert.Equal(2, t.Requests.Count);
    }

    [Fact]
    public async Task A_call_that_is_over_is_a_conflict_on_the_first_connection()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(409, "call_not_live", "The call is over.")));
        var error = await Assert.ThrowsAsync<ConflictException>(() => All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Equal("call_not_live", error.Code);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task The_stream_limit_is_waited_out_as_its_retry_after_says()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) =>
            {
                var limited = Responses.Error(429, "stream_limit", "Too many streams.");
                limited.Headers.TryAddWithoutValidation("Retry-After", "5");
                return Task.FromResult(limited);
            })
            .Text(200, Event(null, "call.ended"), "text/event-stream");

        Assert.Single(await All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Equal(new[] { TimeSpan.FromSeconds(5) }, t.Delays);
    }

    [Fact]
    public async Task A_stream_that_keeps_closing_with_nothing_gives_up_after_max_retries()
    {
        using var t = new TestClient(o => o.MaxRetries = 2);
        t.Handler.Text(200, string.Empty, "text/event-stream")
            .Text(200, string.Empty, "text/event-stream")
            .Text(200, string.Empty, "text/event-stream");

        var error = await Assert.ThrowsAsync<ApiConnectionException>(() => All(t.Client.Calls.StreamEventsAsync("call_1")));

        Assert.Equal("The event stream closed before call.ended.", error.Message);
        Assert.Equal(3, t.Requests.Count);
        Assert.Equal(new[] { TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1) }, t.Delays);
    }

    [Fact]
    public async Task Each_stream_that_received_something_resets_the_count()
    {
        // The API closes a stream after an hour: a long call reconnects many times.
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Text(200, ": keep-alive\n\n", "text/event-stream")
            .Text(200, Event("1-0", "transcript"), "text/event-stream")
            .Text(200, Event(null, "call.ended"), "text/event-stream");

        var events = await All(t.Client.Calls.StreamEventsAsync("call_1"));

        Assert.Equal(2, events.Count);
        Assert.Equal(3, t.Requests.Count);
        Assert.Null(t.Requests[1].Header("Last-Event-ID"));
        Assert.Equal("1-0", t.Requests[2].Header("Last-Event-ID"));
    }

    [Fact]
    public async Task A_stream_with_no_data_within_the_timeout_times_out()
    {
        using var t = new TestClient();
        var silent = new ScriptedStream(ScriptedStream.End.Hang);
        t.Handler.Enqueue((_, _) => Task.FromResult(Stream(silent)));

        var options = new RequestOptions { Timeout = TimeSpan.FromMilliseconds(100), MaxRetries = 0 };
        var error = await Assert.ThrowsAsync<ApiTimeoutException>(() => All(t.Client.Calls.StreamEventsAsync("call_1", null, options)));

        Assert.StartsWith("No data from the event stream in 0.1 seconds.", error.Message, StringComparison.Ordinal);
        Assert.True(silent.IsDisposed);
    }

    [Fact]
    public async Task A_stream_that_stalls_after_an_event_reconnects()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Stream(new ScriptedStream(ScriptedStream.End.Hang, Event("1-0", "transcript")))))
            .Text(200, Event(null, "call.ended"), "text/event-stream");

        var options = new RequestOptions { Timeout = TimeSpan.FromMilliseconds(100) };
        var events = await All(t.Client.Calls.StreamEventsAsync("call_1", null, options));

        Assert.Equal(2, events.Count);
        Assert.Equal("1-0", t.Requests[1].Header("Last-Event-ID"));
    }

    [Fact]
    public async Task Cancelling_stops_a_waiting_stream()
    {
        using var t = new TestClient();
        var silent = new ScriptedStream(ScriptedStream.End.Hang, Event("1-0", "transcript"));
        t.Handler.Enqueue((_, _) => Task.FromResult(Stream(silent)));
        using var cancel = new CancellationTokenSource();

        var seen = new List<string?>();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var e in t.Client.Calls.StreamEventsAsync("call_1", cancellationToken: cancel.Token))
            {
                seen.Add(e.Id);
                cancel.CancelAfter(50);
            }
        });

        Assert.Equal(new[] { "1-0" }, seen);
        Assert.Single(t.Requests);
        Assert.True(silent.IsDisposed);
    }

    [Fact]
    public async Task Breaking_out_of_the_loop_closes_the_stream()
    {
        using var t = new TestClient();
        var open = new ScriptedStream(ScriptedStream.End.Hang, Event("1-0", "transcript"));
        t.Handler.Enqueue((_, _) => Task.FromResult(Stream(open)));

        await foreach (var e in t.Client.Calls.StreamEventsAsync("call_1"))
        {
            Assert.Equal("1-0", e.Id);
            break;
        }

        Assert.True(open.IsDisposed);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Resuming_sends_last_event_id_and_it_is_checked_at_once()
    {
        using var t = new TestClient();
        t.Handler.Text(200, Event(null, "call.ended"), "text/event-stream");
        await All(t.Client.Calls.StreamEventsAsync("call_1", "17-3"));
        Assert.Equal("17-3", t.Single.Header("Last-Event-ID"));

        foreach (var bad in new[] { string.Empty, " 1-0", "1-0\n", "é", new string('a', 65) })
        {
            var error = Assert.Throws<ArgumentException>(() => t.Client.Calls.StreamEventsAsync("call_1", bad));
            Assert.Equal("lastEventId", error.ParamName);
        }

        Assert.Throws<ArgumentException>(() => t.Client.Calls.StreamEventsAsync(string.Empty));
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task An_answer_that_is_not_an_event_stream_is_refused()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"call_1\"}", ("X-Request-Id", "req_ct"));
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(() => All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Equal(
            "The API answered 200 to GET /v1/calls/call_1/events with Content-Type 'application/json', not text/event-stream.",
            error.ApiMessage);
        Assert.Equal("req_ct", error.RequestId);
        Assert.Single(t.Requests);
    }

    [Theory]
    [InlineData("event: transcript\ndata: not json\n\n", "An event of type 'transcript' from /v1/calls/call_1/events is not JSON.")]
    [InlineData("data: [1]\n\n", "Expected a JSON object in an event from /v1/calls/call_1/events, got array.")]
    [InlineData("data: {\"created_at\":5}\n\n", "does not match CallEvent ($.created_at")]
    public async Task An_event_that_does_not_match_is_a_validation_error(string body, string expected)
    {
        using var t = new TestClient();
        t.Handler.Text(200, body, "text/event-stream");
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(() => All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Contains(expected, error.ApiMessage, StringComparison.Ordinal);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task The_reader_follows_the_event_stream_rules()
    {
        // CR alone, CRLF cut between two reads, a field with no colon, "data:" with no space, a
        // NUL in an id (ignored), retry (ignored), and a blank-line-only event (not sent).
        var stream = new ScriptedStream(
            ScriptedStream.End.Eof,
            "id: a\rdata\rdata:x\r\r",
            "retry: 10\r",
            "\n\nid: b\0c\ndata: y\r",
            "\n\r\nid: d\n\n",
            "event: e\ndata: z");
        var reader = new ServerSentEventReader(stream, Timeout.InfiniteTimeSpan, () => { }, "start");

        var first = await reader.ReadAsync(CancellationToken.None);
        Assert.Equal("message", first!.Type);
        Assert.Equal("\nx", first.Data);
        Assert.Equal("a", first.LastEventId);

        var second = await reader.ReadAsync(CancellationToken.None);
        Assert.Equal("y", second!.Data);
        Assert.Equal("a", second.LastEventId);

        // An id with no data is not an event, and an event cut off by the end is dropped.
        Assert.Null(await reader.ReadAsync(CancellationToken.None));
        Assert.Equal("d", reader.LastEventId);
        Assert.Null(await reader.ReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task The_reader_refuses_an_event_too_large_to_hold()
    {
        var line = "data: " + new string('a', ServerSentEventReader.MaxEventBytes) + "\n\n";
        var reader = new ServerSentEventReader(new ScriptedStream(ScriptedStream.End.Eof, line), Timeout.InfiniteTimeSpan, () => { }, null);
        await Assert.ThrowsAsync<InvalidDataException>(() => reader.ReadAsync(CancellationToken.None));

        var many = string.Concat(Enumerable.Repeat("data: " + new string('a', 1000) + "\n", 1100));
        var lines = new ServerSentEventReader(new ScriptedStream(ScriptedStream.End.Eof, many), Timeout.InfiniteTimeSpan, () => { }, null);
        await Assert.ThrowsAsync<InvalidDataException>(() => lines.ReadAsync(CancellationToken.None));
    }

    [Fact]
    public async Task An_event_too_large_is_a_validation_error()
    {
        using var t = new TestClient();
        t.Handler.Text(200, "data: " + new string('a', ServerSentEventReader.MaxEventBytes + 1) + "\n\n", "text/event-stream");
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(() => All(t.Client.Calls.StreamEventsAsync("call_1")));
        Assert.Equal("An event in the stream is larger than 1048576 bytes.", error.ApiMessage);
    }
}

/// <summary>A response body that gives its chunks, then ends, breaks or waits.</summary>
public sealed class ScriptedStream : Stream
{
    private readonly Queue<byte[]> _chunks;
    private readonly End _end;
    private readonly TaskCompletionSource<bool> _disposed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private byte[]? _rest;
    private int _restAt;

    public ScriptedStream(End end, params string[] chunks)
    {
        _end = end;
        _chunks = new Queue<byte[]>(chunks.Select(c => Encoding.UTF8.GetBytes(c)));
    }

    public enum End
    {
        /// <summary>The stream ends.</summary>
        Eof,

        /// <summary>The connection breaks.</summary>
        Drop,

        /// <summary>Nothing more comes, until the read is cancelled or the stream closed.</summary>
        Hang,
    }

    public bool IsDisposed => _disposed.Task.IsCompleted;

    public override bool CanRead => true;

    public override bool CanSeek => false;

    public override bool CanWrite => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    public override void Flush()
    {
    }

    public override int Read(byte[] buffer, int offset, int count) =>
        ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();

    public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
    {
        if (_rest is null && _chunks.Count > 0)
        {
            _rest = _chunks.Dequeue();
            _restAt = 0;
        }

        if (_rest is not null)
        {
            var n = Math.Min(count, _rest.Length - _restAt);
            Array.Copy(_rest, _restAt, buffer, offset, n);
            _restAt += n;
            if (_restAt == _rest.Length)
            {
                _rest = null;
            }

            return n;
        }

        switch (_end)
        {
            case End.Eof:
                return 0;
            case End.Drop:
                throw new IOException("The connection was reset.");
            default:
                await Task.WhenAny(Task.Delay(Timeout.Infinite, cancellationToken), _disposed.Task).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                throw new ObjectDisposedException(nameof(ScriptedStream));
        }
    }

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        _disposed.TrySetResult(true);
        base.Dispose(disposing);
    }
}
