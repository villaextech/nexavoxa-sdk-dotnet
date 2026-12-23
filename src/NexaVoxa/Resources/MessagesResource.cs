using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Text messages: send them, list them, and check a number's STOP.</summary>
public sealed class MessagesResource
{
    private readonly NexaVoxaClient _client;

    internal MessagesResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// One page of your text messages, newest first: every text to or from your contacts,
    /// whoever sent it. <c>await foreach</c> over it for all of them.
    /// </summary>
    /// <remarks>
    /// Texts you receive are listed once replies are on for the number
    /// (<see cref="PhoneNumbersResource.EnableRepliesAsync"/>). Website chat, Facebook and
    /// Instagram messages are in <see cref="ConversationsResource.GetAsync"/>.
    /// </remarks>
    /// <param name="query">Filters, the page size and the cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Message>> ListAsync(
        MessageListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("messages.list"), query, NexaVoxaJsonContext.Default.Message, options, cancellationToken);

    /// <summary>Every text message that matches, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">Filters, the page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The messages.</returns>
    public IAsyncEnumerable<Message> ListAutoPagingAsync(
        MessageListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("messages.list"), query, NexaVoxaJsonContext.Default.Message, options, cancellationToken);

    /// <summary>
    /// Sends a text from the Twilio number you connected; Twilio charges you for it. A new
    /// number is added to your contacts.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Someone who replied STOP is not texted: that is a <see cref="ConflictException"/> with
    /// code <c>recipient_opted_out</c>. A text Twilio refuses comes back with
    /// <see cref="Message.Status"/> <c>failed</c> and the reason in <see cref="Message.Error"/>.
    /// Otherwise the status starts as <c>queued</c> and moves to <c>sent</c>, then
    /// <c>delivered</c> or <c>failed</c>: read it with <see cref="GetAsync"/>. On a connection
    /// that is the organisation's, the key's owner must be an organisation admin.
    /// </para>
    /// <para>
    /// An Idempotency-Key is always sent, so a retry can't text the person twice. A sandbox key
    /// gets a simulated message: nothing is sent or stored, no Twilio is needed, and its id can't
    /// be read back.
    /// </para>
    /// </remarks>
    /// <param name="body">Who to text, and what.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The message.</returns>
    public Task<Message> SendAsync(
        MessageSendParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("messages.send") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.Message,
            options,
            cancellationToken);

    /// <summary>
    /// Whether a number has opted out of your texts: <see cref="OptOutStatus.OptedOut"/> is true
    /// when the person replied STOP, and <see cref="SendAsync"/> then refuses them. Only they can
    /// undo it, by texting START.
    /// </summary>
    /// <remarks>
    /// Only a STOP that reached NexaVoxa is known, so replies must be on for your number. Twilio
    /// keeps its own list as well and blocks those numbers either way.
    /// </remarks>
    /// <param name="number">The number to check, in E.164 (<c>+14155550123</c>).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number's status.</returns>
    public Task<OptOutStatus> GetOptOutStatusAsync(
        string number,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("messages.opt_out_status")
            {
                Query = new[]
                {
                    new KeyValuePair<string, object?>("number", number ?? throw new ArgumentNullException(nameof(number))),
                },
            },
            NexaVoxaJsonContext.Default.OptOutStatus,
            options,
            cancellationToken);

    /// <summary>
    /// A text message and its delivery status. <see cref="Message.Body"/> is empty once your
    /// data-retention period has removed the words.
    /// </summary>
    /// <param name="messageId">The message's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The message.</returns>
    public Task<Message> GetAsync(
        long messageId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("messages.get") { PathParams = new (string, object?)[] { ("message_id", messageId) } },
            NexaVoxaJsonContext.Default.Message,
            options,
            cancellationToken);
}
