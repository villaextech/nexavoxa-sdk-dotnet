using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace NexaVoxa.Models;

/// <summary>
/// Someone who called, texted or wrote to you, or whom you added. Lists leave out
/// <see cref="Notes"/>; <c>Contacts.GetAsync</c> has them. In a conversation, only the id, the
/// names, the number, the email address, the status and <see cref="SmsOptedOut"/> are set.
/// </summary>
public sealed record Contact : NexaVoxaModel
{
    /// <summary>The contact's id (also the id of your conversation with them).</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>contact</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Their name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>Always set: the name, else the number, else the email address.</summary>
    [JsonPropertyName("display_name")]
    public string? DisplayName { get; init; }

    /// <summary>Their number, in E.164. It can't be changed.</summary>
    [JsonPropertyName("phone")]
    public string? Phone { get; init; }

    /// <summary>Their email address, in lower case.</summary>
    [JsonPropertyName("email")]
    public string? Email { get; init; }

    /// <summary><c>new</c>, <c>active</c>, <c>customer</c> or <c>lost</c> (see <see cref="ContactStatus"/>).</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>How they first reached you, e.g. <c>call</c> or <c>manual</c>.</summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>Your labels.</summary>
    [JsonPropertyName("tags")]
    public IReadOnlyList<string>? Tags { get; init; }

    /// <summary>Whether they replied STOP: they can't be texted until they text START.</summary>
    [JsonPropertyName("sms_opted_out")]
    public bool? SmsOptedOut { get; init; }

    /// <summary>When they replied STOP.</summary>
    [JsonPropertyName("sms_opted_out_at")]
    public DateTimeOffset? SmsOptedOutAt { get; init; }

    /// <summary>How many calls you have had with them.</summary>
    [JsonPropertyName("call_count")]
    public int? CallCount { get; init; }

    /// <summary>When they first got in touch.</summary>
    [JsonPropertyName("first_seen_at")]
    public DateTimeOffset? FirstSeenAt { get; init; }

    /// <summary>When they last got in touch.</summary>
    [JsonPropertyName("last_seen_at")]
    public DateTimeOffset? LastSeenAt { get; init; }

    /// <summary>When the contact was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When the contact last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>Your notes about them. Only <c>Contacts.GetAsync</c>, create and update return them.</summary>
    [JsonPropertyName("notes")]
    public string? Notes { get; init; }

    /// <summary>
    /// Only from <c>Contacts.CreateAsync</c>: true when it was added, false when you already had
    /// the contact (it is returned as it is, unchanged).
    /// </summary>
    [JsonPropertyName("created")]
    public bool? Created { get; init; }
}

/// <summary>Why a text failed.</summary>
public sealed record MessageError : NexaVoxaModel
{
    /// <summary>Twilio's error code (e.g. <c>30006</c>), or null when Twilio gave none.</summary>
    [JsonPropertyName("code")]
    public int? Code { get; init; }

    /// <summary>What it means, in plain words.</summary>
    [JsonPropertyName("message")]
    public string? Message { get; init; }
}

/// <summary>
/// A message: a text (<c>sms</c>), or in a conversation also a website chat, Facebook or
/// Instagram message.
/// </summary>
public sealed record Message : NexaVoxaModel
{
    /// <summary>The message's id. A sandbox key's simulated text has one that can't be read back.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>message</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary><c>sms</c>, <c>widget</c>, <c>facebook</c> or <c>instagram</c> (see <see cref="MessageChannel"/>).</summary>
    [JsonPropertyName("channel")]
    public string? Channel { get; init; }

    /// <summary><c>inbound</c> (they sent it) or <c>outbound</c> (see <see cref="MessageDirection"/>).</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }

    /// <summary>The number it came from, for a text.</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The number it went to, for a text.</summary>
    [JsonPropertyName("to")]
    public string? To { get; init; }

    /// <summary>The contact it is with (<c>Contacts.GetAsync</c>).</summary>
    [JsonPropertyName("contact_id")]
    public long? ContactId { get; init; }

    /// <summary>What it says; empty once your data-retention period has removed the words.</summary>
    [JsonPropertyName("body")]
    public string? Body { get; init; }

    /// <summary>
    /// <c>queued</c>, <c>sent</c>, <c>delivered</c> or <c>failed</c> for a text you sent, and
    /// <c>received</c> for one you got (see <see cref="MessageStatus"/>).
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Why it failed, when <see cref="Status"/> is <c>failed</c>.</summary>
    [JsonPropertyName("error")]
    public MessageError? Error { get; init; }

    /// <summary>Who sent it, for one you sent: e.g. <c>owner</c> (the API) or <c>inbox</c> (a reply).</summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>Whether it was simulated (a sandbox key): nothing was sent or stored.</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }

    /// <summary>When it was sent or received.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }
}

/// <summary>Whether a number has opted out of your texts (replied STOP).</summary>
public sealed record OptOutStatus : NexaVoxaModel
{
    /// <summary>The object type: <c>opt_out_status</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The number, in E.164.</summary>
    [JsonPropertyName("number")]
    public string? Number { get; init; }

    /// <summary>Whether they replied STOP: <c>Messages.SendAsync</c> then refuses them. Only they can undo it, by texting START.</summary>
    [JsonPropertyName("opted_out")]
    public bool? OptedOut { get; init; }

    /// <summary>When they replied STOP.</summary>
    [JsonPropertyName("opted_out_at")]
    public DateTimeOffset? OptedOutAt { get; init; }
}

/// <summary>The newest thing in a conversation, as the list shows it.</summary>
public sealed record ConversationLastItem : NexaVoxaModel
{
    /// <summary><c>message</c>, <c>call</c>, <c>missed_call</c> or <c>note</c> (see <see cref="ConversationItemType"/>).</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>For a message: its channel (see <see cref="MessageChannel"/>).</summary>
    [JsonPropertyName("channel")]
    public string? Channel { get; init; }

    /// <summary><c>inbound</c> or <c>outbound</c>.</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }

    /// <summary>The start of it.</summary>
    [JsonPropertyName("preview")]
    public string? Preview { get; init; }

    /// <summary>When it happened.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }
}

/// <summary>A channel you could answer a conversation on, and why not when you can't.</summary>
public sealed record ReplyChannel : NexaVoxaModel
{
    /// <summary>The channel (see <see cref="MessageChannel"/>).</summary>
    [JsonPropertyName("channel")]
    public string? Channel { get; init; }

    /// <summary>Whether <c>Conversations.ReplyAsync</c> can use it now.</summary>
    [JsonPropertyName("can_reply")]
    public bool? CanReply { get; init; }

    /// <summary>Why it can't be used, when <see cref="CanReply"/> is false.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }
}

/// <summary>A call, as a conversation shows it.</summary>
public sealed record ConversationCall : NexaVoxaModel
{
    /// <summary>The call's id (<c>Calls.GetAsync</c>); null when that would not show you the call.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>The agent on the call.</summary>
    [JsonPropertyName("agent_name")]
    public string? AgentName { get; init; }

    /// <summary>How long it lasted, in seconds.</summary>
    [JsonPropertyName("duration_secs")]
    public double? DurationSecs { get; init; }

    /// <summary>What it achieved (see <see cref="CallOutcomes"/>).</summary>
    [JsonPropertyName("outcome")]
    public string? Outcome { get; init; }

    /// <summary>
    /// Whether you may see what was said. When false, <see cref="Summary"/>,
    /// <see cref="CallerSaid"/> and the recording are left out.
    /// </summary>
    [JsonPropertyName("content_visible")]
    public bool? ContentVisible { get; init; }

    /// <summary>One short line about the outcome.</summary>
    [JsonPropertyName("outcome_detail")]
    public string? OutcomeDetail { get; init; }

    /// <summary>A summary of the call.</summary>
    [JsonPropertyName("summary")]
    public string? Summary { get; init; }

    /// <summary>What the caller said first.</summary>
    [JsonPropertyName("caller_said")]
    public string? CallerSaid { get; init; }

    /// <summary>Whether there is a recording.</summary>
    [JsonPropertyName("has_recording")]
    public bool? HasRecording { get; init; }
}

/// <summary>A call you missed, as a conversation shows it.</summary>
public sealed record ConversationMissedCall : NexaVoxaModel
{
    /// <summary>The missed call's id.</summary>
    [JsonPropertyName("id")]
    public long? Id { get; init; }

    /// <summary>Why nobody answered, e.g. <c>no_agent</c>.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    /// <summary>Whether they were texted back.</summary>
    [JsonPropertyName("texted_back")]
    public bool? TextedBack { get; init; }
}

/// <summary>A note of your team's in a conversation. It is never sent.</summary>
public sealed record ConversationNote : NexaVoxaModel
{
    /// <summary>The note's id.</summary>
    [JsonPropertyName("id")]
    public long? Id { get; init; }

    /// <summary>What it says.</summary>
    [JsonPropertyName("body")]
    public string? Body { get; init; }

    /// <summary>Who wrote it.</summary>
    [JsonPropertyName("author")]
    public string? Author { get; init; }
}

/// <summary>
/// One thing in a conversation. <see cref="Type"/> says which of <see cref="Message"/>,
/// <see cref="Call"/>, <see cref="MissedCall"/> and <see cref="Note"/> is set.
/// </summary>
public sealed record ConversationItem : NexaVoxaModel
{
    /// <summary>The object type: <c>conversation_item</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary><c>message</c>, <c>call</c>, <c>missed_call</c> or <c>note</c> (see <see cref="ConversationItemType"/>).</summary>
    [JsonPropertyName("type")]
    public string? Type { get; init; }

    /// <summary>When it happened.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>The message, when <see cref="Type"/> is <c>message</c>.</summary>
    [JsonPropertyName("message")]
    public Message? Message { get; init; }

    /// <summary>The call, when <see cref="Type"/> is <c>call</c>.</summary>
    [JsonPropertyName("call")]
    public ConversationCall? Call { get; init; }

    /// <summary>The missed call, when <see cref="Type"/> is <c>missed_call</c>.</summary>
    [JsonPropertyName("missed_call")]
    public ConversationMissedCall? MissedCall { get; init; }

    /// <summary>The note, when <see cref="Type"/> is <c>note</c>.</summary>
    [JsonPropertyName("note")]
    public ConversationNote? Note { get; init; }
}

/// <summary>
/// One page of a conversation's items, newest first. For the next page, pass
/// <see cref="NextStartingAfter"/> as <see cref="ConversationItemListParams.StartingAfter"/>, or
/// use <c>Conversations.ListItemsAutoPagingAsync</c> for every item.
/// </summary>
public sealed record ConversationItemList : ListObject<ConversationItem>
{
    /// <summary>Whether more items follow.</summary>
    [JsonPropertyName("has_more")]
    public bool? HasMore { get; init; }

    /// <summary>Where the next page starts (send it back as it is); null on the last page.</summary>
    [JsonPropertyName("next_starting_after")]
    public string? NextStartingAfter { get; init; }
}

/// <summary>
/// Everything between you and one contact: calls, texts, chats, missed calls and notes. Its id
/// is the contact's id. Lists carry <see cref="Contact"/>, <see cref="LastItem"/> and
/// <see cref="UnreadCount"/>; <c>Conversations.GetAsync</c> adds the read marks,
/// <see cref="ReplyChannels"/>, <see cref="DefaultChannel"/> and a page of <see cref="Items"/>.
/// <c>Conversations.MarkReadAsync</c> returns only the id, <see cref="UnreadCount"/> and
/// <see cref="LastReadAt"/>.
/// </summary>
public sealed record Conversation : NexaVoxaModel
{
    /// <summary>The conversation's id: the contact's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>conversation</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Who it is with.</summary>
    [JsonPropertyName("contact")]
    public Contact? Contact { get; init; }

    /// <summary>The newest thing in it (in lists).</summary>
    [JsonPropertyName("last_item")]
    public ConversationLastItem? LastItem { get; init; }

    /// <summary>What they sent or rang about since it was last marked read.</summary>
    [JsonPropertyName("unread_count")]
    public int? UnreadCount { get; init; }

    /// <summary>When it was last marked read.</summary>
    [JsonPropertyName("last_read_at")]
    public DateTimeOffset? LastReadAt { get; init; }

    /// <summary>The time to pass to <c>Conversations.MarkReadAsync</c> to mark read what you have seen.</summary>
    [JsonPropertyName("read_up_to")]
    public DateTimeOffset? ReadUpTo { get; init; }

    /// <summary>Where you can answer, and why not.</summary>
    [JsonPropertyName("reply_channels")]
    public IReadOnlyList<ReplyChannel>? ReplyChannels { get; init; }

    /// <summary>The channel a reply goes on when you name none: the one they last wrote on.</summary>
    [JsonPropertyName("default_channel")]
    public string? DefaultChannel { get; init; }

    /// <summary>A page of what is in it, newest first (from <c>Conversations.GetAsync</c>).</summary>
    [JsonPropertyName("items")]
    public ConversationItemList? Items { get; init; }
}
