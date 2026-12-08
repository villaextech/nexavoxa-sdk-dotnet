using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Phone calls and browser calls: place them, read them, erase what was said.</summary>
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
}
