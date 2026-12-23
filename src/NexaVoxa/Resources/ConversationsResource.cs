using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>
/// Conversations: everything between you and one contact (texts, website chat, Facebook and
/// Instagram messages, calls, missed calls and notes), and replies to it. A conversation's id is
/// its contact's id.
/// </summary>
public sealed class ConversationsResource
{
    private readonly NexaVoxaClient _client;

    internal ConversationsResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// One page of your conversations, newest activity first: one per contact with any call,
    /// text, chat or missed call. <c>await foreach</c> over it for all of them.
    /// </summary>
    /// <remarks>
    /// <see cref="Conversation.LastItem"/> is the newest thing in each;
    /// <see cref="Conversation.UnreadCount"/> counts what they sent or rang about since it was last
    /// marked read, here or in the dashboard. The cursor (<see cref="Page{T}.NextStartingAfter"/>)
    /// is a place in the list, not a conversation's id.
    /// </remarks>
    /// <param name="query">The page size and the cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Conversation>> ListAsync(
        ConversationListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("conversations.list"), query, NexaVoxaJsonContext.Default.Conversation, options, cancellationToken);

    /// <summary>Every conversation, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The conversations.</returns>
    public IAsyncEnumerable<Conversation> ListAutoPagingAsync(
        ConversationListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("conversations.list"), query, NexaVoxaJsonContext.Default.Conversation, options, cancellationToken);

    /// <summary>
    /// A conversation, with one page of what is in it (<see cref="Conversation.Items"/>, newest
    /// first). For every item, <see cref="ListItemsAutoPagingAsync"/>.
    /// </summary>
    /// <remarks>
    /// Each item has a <see cref="ConversationItem.Type"/> and is filled in under that name. A call
    /// keeps its content to the people who may open it in the Call Log: for anyone else
    /// <see cref="ConversationCall.ContentVisible"/> is false and the summary, the caller's words
    /// and the recording are left out. <see cref="Conversation.ReplyChannels"/> says where you can
    /// answer, and why not. Reading does not mark anything read: <see cref="MarkReadAsync"/> does.
    /// </remarks>
    /// <param name="conversationId">The conversation's id (its contact's id).</param>
    /// <param name="query">How many items, and where they start (the items' <see cref="ConversationItemList.NextStartingAfter"/>).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The conversation.</returns>
    public Task<Conversation> GetAsync(
        long conversationId,
        ConversationItemListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        List<KeyValuePair<string, object?>>? pairs = null;
        if (query is not null)
        {
            pairs = new List<KeyValuePair<string, object?>>(query.Query());
            if (query.StartingAfterText is not null)
            {
                pairs.Add(new KeyValuePair<string, object?>("starting_after", query.StartingAfterText));
            }
        }

        return _client.RequestAsync(
            new ApiRequest("conversations.get") { PathParams = Path(conversationId), Query = pairs },
            NexaVoxaJsonContext.Default.Conversation,
            options,
            cancellationToken);
    }

    /// <summary>
    /// Everything in a conversation, newest first, fetched a page at a time as the loop reaches
    /// it.
    /// </summary>
    /// <param name="conversationId">The conversation's id (its contact's id).</param>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The conversation's items.</returns>
    public IAsyncEnumerable<ConversationItem> ListItemsAutoPagingAsync(
        long conversationId,
        ConversationItemListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(
            new ApiRequest("conversations.get") { PathParams = Path(conversationId) },
            query,
            NexaVoxaJsonContext.Default.ConversationItem,
            options,
            cancellationToken);

    /// <summary>
    /// Marks a conversation read, for everyone who shares it (the dashboard included). The mark
    /// never moves back.
    /// </summary>
    /// <param name="conversationId">The conversation's id (its contact's id).</param>
    /// <param name="body">
    /// Up to when (<see cref="ConversationReadParams.UpTo"/>: the conversation's
    /// <see cref="Conversation.ReadUpTo"/>, so that something that arrived since you read it stays
    /// unread); null for now.
    /// </param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>
    /// The conversation's <see cref="Conversation.Id"/>, <see cref="Conversation.UnreadCount"/>
    /// (what is still unread, such as a text that arrived after the mark) and
    /// <see cref="Conversation.LastReadAt"/>; this answer has no other fields.
    /// </returns>
    public Task<Conversation> MarkReadAsync(
        long conversationId,
        ConversationReadParams? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("conversations.mark_read") { PathParams = Path(conversationId), Body = ApiRequest.Fields(body) },
            NexaVoxaJsonContext.Default.Conversation,
            options,
            cancellationToken);

    /// <summary>
    /// Replies in a conversation, on the channel they last wrote to you on or the one you name,
    /// and marks it read up to the reply.
    /// </summary>
    /// <remarks>
    /// A text follows the rules of <see cref="MessagesResource.SendAsync"/>: an organisation admin
    /// for the organisation's Twilio, never to someone who replied STOP, and a text Twilio refuses
    /// comes back with status <c>failed</c>. A channel that can't be used now is a
    /// <see cref="ConflictException"/>. A reply on your website chat holds the AI back for a while,
    /// as in the dashboard. An Idempotency-Key is always sent, so a retry can't send it twice. A
    /// sandbox key gets a simulated message: nothing is sent, stored or marked read.
    /// </remarks>
    /// <param name="conversationId">The conversation's id (its contact's id).</param>
    /// <param name="body">What to say, and on which channel.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The message sent.</returns>
    public Task<Message> ReplyAsync(
        long conversationId,
        ConversationReplyParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("conversations.reply")
            {
                PathParams = Path(conversationId),
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.Message,
            options,
            cancellationToken);

    private static (string, object?)[] Path(long conversationId) => new (string, object?)[] { ("conversation_id", conversationId) };
}
