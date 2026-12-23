using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa;

// Following a live call: GET /v1/calls/{call_id}/events, a text/event-stream.
public sealed partial class NexaVoxaClient
{
    private const string EventStreamType = "text/event-stream";

    // The API's limit on Last-Event-ID.
    private const int MaxEventIdLength = 64;

    /// <summary>A live call's events, reconnecting with <c>Last-Event-ID</c> until <c>call.ended</c>.</summary>
    internal IAsyncEnumerable<CallEvent> CallEvents(
        string callId,
        string? lastEventId,
        RequestOptions? options,
        CancellationToken cancellationToken)
    {
        if (lastEventId is not null)
        {
            CheckEventId(lastEventId, nameof(lastEventId));
        }

        // Prepared now: a bad id or option throws where the method was called.
        var first = Prepare(EventsRequest(callId, lastEventId), options);
        return ReadCallEventsAsync(callId, lastEventId, options, first, cancellationToken);
    }

    private static ApiRequest EventsRequest(string callId, string? lastEventId)
    {
        var headers = new List<KeyValuePair<string, string>> { new("Accept", EventStreamType) };
        if (lastEventId is not null)
        {
            headers.Add(new KeyValuePair<string, string>("Last-Event-ID", lastEventId));
        }

        return new ApiRequest("calls.events")
        {
            PathParams = new (string, object?)[] { ("call_id", callId) },
            Headers = headers,
        };
    }

    private static void CheckEventId(string id, string name)
    {
        if (!IsEventId(id))
        {
            throw new ArgumentException(
                $"An event id is 1 to {MaxEventIdLength.ToString(System.Globalization.CultureInfo.InvariantCulture)} printable ASCII characters: "
                + "the Id of an event from this stream.",
                name);
        }
    }

    private static bool IsEventId(string id)
    {
        if (id.Length is 0 or > MaxEventIdLength || id.Trim().Length != id.Length)
        {
            return false;
        }

        foreach (var ch in id)
        {
            if (ch is < ' ' or > '~')
            {
                return false;
            }
        }

        return true;
    }

    private async IAsyncEnumerable<CallEvent> ReadCallEventsAsync(
        string callId,
        string? lastEventId,
        RequestOptions? options,
        PreparedRequest first,
        CancellationToken token,
        [EnumeratorCancellation] CancellationToken enumeratorToken = default)
    {
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(token, enumeratorToken);
        var cancel = linked.Token;
        var maxRetries = first.MaxRetries ?? _maxRetries;
        var idleTimeout = first.Timeout ?? _timeout;
        var prepared = first;
        var reconnecting = false;

        // Reconnects in a row that received nothing at all, not even a keep-alive.
        var emptyReconnects = 0;
        while (true)
        {
            var raw = await OpenEventStreamAsync(prepared, reconnecting, cancel).ConfigureAwait(false);
            if (raw is null)
            {
                // The call ended while we were away and every event has been sent.
                yield break;
            }

            var response = raw.Open!;
            var received = false;
            Exception? dropped = null;
            try
            {
                var reader = new ServerSentEventReader(
                    await BodyStreamAsync(response, cancel).ConfigureAwait(false),
                    idleTimeout,
                    response.Dispose,
                    lastEventId);
                while (true)
                {
                    var step = await NextEventAsync(reader, raw, cancel).ConfigureAwait(false);
                    received |= reader.ReceivedAny;
                    if (step.Event is null)
                    {
                        dropped = step.Dropped;
                        break;
                    }

                    if (IsEventId(step.LastEventId))
                    {
                        lastEventId = step.LastEventId;
                    }

                    yield return step.Event;
                    if (step.Event.Event == CallEventType.CallEnded)
                    {
                        yield break;
                    }
                }
            }
            finally
            {
                response.Dispose();
            }

            // The stream closed before call.ended (the API closes it after an hour), or the
            // connection dropped: carry on from the last event.
            if (received)
            {
                emptyReconnects = 0;
            }
            else if (emptyReconnects >= maxRetries)
            {
                throw dropped is TimeoutException
                    ? new ApiTimeoutException(dropped.Message, dropped)
                    : new ApiConnectionException(
                        dropped is null || string.IsNullOrEmpty(dropped.Message)
                            ? "The event stream closed before call.ended."
                            : dropped.Message,
                        dropped);
            }
            else
            {
                emptyReconnects++;
            }

            await DelayAsync(RetryPolicy.RetryDelay(Math.Max(emptyReconnects - 1, 0), null, NextRandom(), UtcNow()), cancel)
                .ConfigureAwait(false);
            reconnecting = true;
            prepared = Prepare(EventsRequest(callId, lastEventId), options);
        }
    }

    /// <summary>
    /// Opens the stream. Null when reconnecting finds the call over with nothing left to send
    /// (409 <c>call_not_live</c>); on the first connection that is thrown.
    /// </summary>
    private async Task<RawResponse?> OpenEventStreamAsync(PreparedRequest prepared, bool reconnecting, CancellationToken cancel)
    {
        RawResponse raw;
        try
        {
            raw = await SendAsync(prepared, cancel, stream: true).ConfigureAwait(false);
        }
        catch (ConflictException e) when (reconnecting && e.Code == "call_not_live")
        {
            return null;
        }

        if (raw.Open is null)
        {
            throw new ApiResponseValidationException(
                $"The API answered {raw.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)} to {raw.Method} {raw.Path} with no body, not an event stream.",
                raw.Response,
                Json.Text(raw.Body),
                null,
                null);
        }

        if (raw.Headers.TryGetValue("Content-Type", out var contentType) && !IsEventStream(contentType))
        {
            raw.Open.Dispose();
            throw new ApiResponseValidationException(
                $"The API answered {raw.StatusCode.ToString(System.Globalization.CultureInfo.InvariantCulture)} to {raw.Method} {raw.Path} with Content-Type '{contentType}', not {EventStreamType}.",
                raw.Response,
                string.Empty,
                null,
                null);
        }

        return raw;
    }

    private static bool IsEventStream(string contentType)
    {
        var semicolon = contentType.IndexOf(';');
        var mediaType = (semicolon < 0 ? contentType : contentType.Substring(0, semicolon)).Trim();
        return string.Equals(mediaType, EventStreamType, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<Stream> BodyStreamAsync(HttpResponseMessage response, CancellationToken cancel)
    {
        try
        {
#if NET5_0_OR_GREATER
            return await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
#else
            return await response.Content.ReadAsStreamAsync().ConfigureAwait(false);
#endif
        }
        catch (Exception e) when (cancel.IsCancellationRequested)
        {
            throw new OperationCanceledException("The request was cancelled.", e, cancel);
        }
    }

    /// <summary>The next event; or no event, when the stream ended or dropped (and why it dropped).</summary>
    private static async Task<EventStep> NextEventAsync(ServerSentEventReader reader, RawResponse raw, CancellationToken cancel)
    {
        ServerSentEvent? sse;
        try
        {
            sse = await reader.ReadAsync(cancel).ConfigureAwait(false);
        }
        catch (Exception e) when (cancel.IsCancellationRequested)
        {
            throw new OperationCanceledException("The request was cancelled.", e, cancel);
        }
        catch (InvalidDataException e)
        {
            throw new ApiResponseValidationException(e.Message, raw.Response, string.Empty, null, e);
        }
        catch (Exception e) when (e is TimeoutException or IOException or HttpRequestException or ObjectDisposedException or WebException)
        {
            return new EventStep(null, string.Empty, e);
        }

        return sse is null
            ? new EventStep(null, string.Empty, null)
            : new EventStep(ParseEvent(sse, raw), sse.LastEventId, null);
    }

    private static CallEvent ParseEvent(ServerSentEvent sse, RawResponse raw)
    {
        if (!Json.TryParse(Encoding.UTF8.GetBytes(sse.Data), out var document))
        {
            throw new ApiResponseValidationException(
                $"An event of type '{sse.Type}' from {raw.Path} is not JSON.",
                raw.Response,
                sse.Data,
                null,
                null);
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new ApiResponseValidationException(
                    $"Expected a JSON object in an event from {raw.Path}, got {Json.KindName(root.ValueKind)}.",
                    raw.Response,
                    sse.Data,
                    root.Clone(),
                    null);
            }

            CallEvent? model;
            try
            {
                model = root.Deserialize(NexaVoxaJsonContext.Default.CallEvent);
            }
            catch (JsonException e)
            {
                throw new ApiResponseValidationException(Mismatch(raw, nameof(CallEvent), e), raw.Response, sse.Data, root.Clone(), e);
            }

            if (model is null)
            {
                throw new ApiResponseValidationException(
                    $"Expected a JSON object in an event from {raw.Path}, got null.",
                    raw.Response,
                    sse.Data,
                    root.Clone(),
                    null);
            }

            if (model.Event is null && sse.Type != "message")
            {
                model = model with { Event = sse.Type };
            }

            model.Response = raw.Response;
            return model;
        }
    }

    private readonly struct EventStep
    {
        public EventStep(CallEvent? @event, string lastEventId, Exception? dropped)
        {
            Event = @event;
            LastEventId = lastEventId;
            Dropped = dropped;
        }

        public CallEvent? Event { get; }

        public string LastEventId { get; }

        public Exception? Dropped { get; }
    }
}
