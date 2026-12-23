using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>
/// Phone calls and browser calls: place them, read them, erase what was said, and follow and
/// steer a live one.
/// </summary>
public sealed class CallsResource
{
    private readonly NexaVoxaClient _client;

    internal CallsResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// Places an outbound call: <see cref="CallCreateParams.AgentId"/> telephones
    /// <see cref="CallCreateParams.To"/> (E.164, e.g. <c>+14155550100</c>).
    /// </summary>
    /// <remarks>
    /// With a live key this rings a real phone and is charged. With a sandbox key
    /// (<c>nxa_test_</c>) nothing is dialled or charged and the call gets a canned transcript. An
    /// Idempotency-Key is always sent; pass your own (<see cref="RequestOptions.IdempotencyKey"/>)
    /// to repeat the request safely from another process. The client sends it again only when the
    /// API refused it or never received it, or after a timeout, when the API answers the repeat
    /// from its record under the key. A 5xx is thrown, not retried: the call may have been
    /// placed, so look it up (<see cref="CallListParams.To"/>) before you place it again.
    /// </remarks>
    /// <param name="body">Who calls whom.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The call, queued.</returns>
    public Task<Call> CreateAsync(
        CallCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.Call,
            options,
            cancellationToken);

    /// <summary>One page of your calls, newest first. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="query">Filters, the page size and the cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Call>> ListAsync(
        CallListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("calls.list"), query, NexaVoxaJsonContext.Default.Call, options, cancellationToken);

    /// <summary>Every call that matches, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">Filters, the page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The calls.</returns>
    public IAsyncEnumerable<Call> ListAutoPagingAsync(
        CallListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("calls.list"), query, NexaVoxaJsonContext.Default.Call, options, cancellationToken);

    /// <summary>A call, with its transcript, summary and captured data once it has ended.</summary>
    /// <param name="callId">The call's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The call.</returns>
    public Task<Call> GetAsync(
        string callId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.get") { PathParams = new (string, object?)[] { ("call_id", callId) } },
            NexaVoxaJsonContext.Default.Call,
            options,
            cancellationToken);

    /// <summary>
    /// Erases what was said on a call: its transcript, summary, captured data and recordings. The
    /// call itself (time, duration, cost) stays. It can't be undone.
    /// </summary>
    /// <param name="callId">The call's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What was erased.</returns>
    public Task<CallErasure> EraseAsync(
        string callId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.erase") { PathParams = new (string, object?)[] { ("call_id", callId) } },
            NexaVoxaJsonContext.Default.CallErasure,
            options,
            cancellationToken);

    /// <summary>A link to a call's recording, valid for a short time.</summary>
    /// <param name="callId">The call's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The recording's link.</returns>
    public Task<CallRecording> GetRecordingAsync(
        string callId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.recording") { PathParams = new (string, object?)[] { ("call_id", callId) } },
            NexaVoxaJsonContext.Default.CallRecording,
            options,
            cancellationToken);

    /// <summary>Sets how a call went (see <see cref="CallOutcomes"/>), overriding the one the analysis chose.</summary>
    /// <param name="callId">The call's id.</param>
    /// <param name="body">The outcome.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The call as it is now.</returns>
    public Task<Call> SetOutcomeAsync(
        string callId,
        CallOutcomeSetParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.set_outcome")
            {
                PathParams = new (string, object?)[] { ("call_id", callId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.Call,
            options,
            cancellationToken);

    /// <summary>
    /// Starts a browser call from your server: the answer holds what your web page needs to join
    /// it (a LiveKit URL and token).
    /// </summary>
    /// <param name="body">The agent, and what it should know.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The call's connection details.</returns>
    public Task<WebCall> CreateWebAsync(
        WebCallCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.create_web") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.WebCall,
            options,
            cancellationToken);

    /// <summary>Starts a browser call with a publishable key (<c>pk_...</c>), as a web page does.</summary>
    /// <remarks>
    /// This route is meant for browsers: a web page calls it directly with the agent's publishable
    /// key, and the API checks the page's <c>Origin</c> against the key's <c>allowed_origins</c>.
    /// It does not send your API key. From a server, use <see cref="CreateWebAsync"/> instead; this
    /// method exists for testing a key's settings, and <see cref="BrowserCallCreateParams.Origin"/>
    /// sets the <c>Origin</c> header (it must be one the key allows). It is never retried after the
    /// request may have reached the API, because the API can't de-duplicate it (it takes no
    /// Idempotency-Key).
    /// </remarks>
    /// <param name="body">The publishable key, and the origin to send.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The call's connection details.</returns>
    public Task<WebCall> CreateBrowserAsync(
        BrowserCallCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(body, nameof(body));

        var request = new ApiRequest("calls.create_browser") { Body = ApiRequest.Fields(body) };
        if (!string.IsNullOrEmpty(body.Origin))
        {
            request.Headers = new List<KeyValuePair<string, string>> { new("Origin", body.Origin!) };
        }

        return _client.RequestAsync(request, NexaVoxaJsonContext.Default.WebCall, options, cancellationToken);
    }

    /// <summary>
    /// Follows a live call as it happens: everything since the call began, then each event as it
    /// comes (the transcript, the agent's state, tools, mutes, transfers), until
    /// <c>call.ended</c>, which is always the last.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The events come from a <c>text/event-stream</c>. When the connection closes before
    /// <c>call.ended</c> (the API closes it after an hour) or drops, the stream connects again by
    /// itself with <c>Last-Event-ID</c> and carries on after the last event it received; when the
    /// call is over by then and nothing is left to send, the stream just ends. It gives up after
    /// <see cref="RequestOptions.MaxRetries"/> reconnects in a row that receive nothing, with
    /// <see cref="ApiConnectionException"/> (<see cref="ApiTimeoutException"/> when nothing came
    /// within the timeout). The timeout applies to each wait for data; the API sends a keep-alive
    /// every 15 seconds, so keep it longer than that.
    /// </para>
    /// <para>
    /// Over already (its events are kept 15 minutes) is a <see cref="ConflictException"/> with
    /// code <c>call_not_live</c>. New kinds of event can be added: skip one you do not know.
    /// Break out of the loop to stop following the call.
    /// </para>
    /// </remarks>
    /// <param name="callId">The call's id.</param>
    /// <param name="lastEventId">
    /// Resume after this event (the <see cref="CallEvent.Id"/> of the last one you handled), when
    /// you follow the call again after stopping. Null for everything since the call began.
    /// </param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the stream.</param>
    /// <returns>The call's events.</returns>
    /// <example>
    /// <code>
    /// await foreach (var e in client.Calls.StreamEventsAsync(call.Id))
    /// {
    ///     if (e.Event == CallEventType.Transcript) Console.WriteLine(e.Data!["text"]);
    /// }
    /// </code>
    /// </example>
    public IAsyncEnumerable<CallEvent> StreamEventsAsync(
        string callId,
        string? lastEventId = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.CallEvents(callId, lastEventId, options, cancellationToken);

    /// <summary>
    /// Hangs up a live call at once, even in the middle of a sentence. Also stops a call that is
    /// still ringing. To say goodbye first, use <see cref="SayAsync"/> with
    /// <see cref="CallSayParams.EndAfter"/>.
    /// </summary>
    /// <remarks>
    /// Ending a call that is already hanging up succeeds; once it is over the answer is a
    /// <see cref="ConflictException"/> with code <c>call_not_live</c>.
    /// </remarks>
    /// <param name="callId">The call's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The command, started.</returns>
    public Task<CallAction> EndAsync(
        string callId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.end") { PathParams = new (string, object?)[] { ("call_id", callId) } },
            NexaVoxaJsonContext.Default.CallAction,
            options,
            cancellationToken);

    /// <summary>
    /// Mutes the agent (the default) or the caller on a live call. A muted agent keeps listening,
    /// so the transcript goes on, but says nothing until it is unmuted. A muted caller is not
    /// heard by the agent, and what they say meanwhile is not in the transcript.
    /// </summary>
    /// <remarks>
    /// While either side is muted the call is not ended for silence. The agent's maximum call
    /// length still applies, and the call is still billed. Muting twice changes nothing.
    /// </remarks>
    /// <param name="callId">The call's id.</param>
    /// <param name="body">Who to mute (see <see cref="MuteTarget"/>); null mutes the agent.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The command, done, with who is muted now.</returns>
    public Task<CallAction> MuteAsync(
        string callId,
        CallMuteParams? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.mute")
            {
                PathParams = new (string, object?)[] { ("call_id", callId) },
                Body = ApiRequest.Fields(body),
            },
            NexaVoxaJsonContext.Default.CallAction,
            options,
            cancellationToken);

    /// <summary>
    /// Undoes <see cref="MuteAsync"/> for the same target. The agent does not answer what was said
    /// in the meantime: it speaks again from the caller's next turn, or with
    /// <see cref="SayAsync"/>.
    /// </summary>
    /// <param name="callId">The call's id.</param>
    /// <param name="body">Who to unmute (see <see cref="MuteTarget"/>); null unmutes the agent.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The command, done, with who is muted now.</returns>
    public Task<CallAction> UnmuteAsync(
        string callId,
        CallMuteParams? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.unmute")
            {
                PathParams = new (string, object?)[] { ("call_id", callId) },
                Body = ApiRequest.Fields(body),
            },
            NexaVoxaJsonContext.Default.CallAction,
            options,
            cancellationToken);

    /// <summary>
    /// Has the agent say something on a live call; the conversation goes on from there, and the
    /// line stays in the transcript.
    /// </summary>
    /// <remarks>
    /// Answers once the line is queued, not once it has been said. Agents on a speech-to-speech
    /// model (such as Gemini Live) are asked to say exactly these words and can now and then vary
    /// them slightly; all other agents say them as written. While the agent is muted this is a
    /// <see cref="ConflictException"/> with code <c>agent_muted</c>.
    /// </remarks>
    /// <param name="callId">The call's id.</param>
    /// <param name="body">What to say, and whether to interrupt or hang up after.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The command, started.</returns>
    public Task<CallAction> SayAsync(
        string callId,
        CallSayParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.say")
            {
                PathParams = new (string, object?)[] { ("call_id", callId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.CallAction,
            options,
            cancellationToken);

    /// <summary>
    /// Passes the caller of a live phone call to a phone number or SIP address. The agent leaves
    /// the call when they are connected.
    /// </summary>
    /// <remarks>
    /// Answers as soon as the transfer has started. How it went is a <c>call.transfer</c> event
    /// (<c>completed</c> or <c>failed</c>) on <see cref="StreamEventsAsync"/>; after a transfer
    /// that failed, the agent is still on the call. Phone calls only: a browser call is a
    /// <see cref="ConflictException"/> with code <c>cannot_transfer</c>.
    /// </remarks>
    /// <param name="callId">The call's id.</param>
    /// <param name="body">Where to send the caller, and what the agent says first.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The command, started.</returns>
    public Task<CallAction> TransferAsync(
        string callId,
        CallTransferParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("calls.transfer")
            {
                PathParams = new (string, object?)[] { ("call_id", callId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.CallAction,
            options,
            cancellationToken);
}
