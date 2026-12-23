namespace NexaVoxa.Models;

// The values the API uses today for fields with a fixed set of choices. The fields themselves
// are strings, so a value the API adds later is passed through, never an error.

/// <summary>Values of <see cref="Call.Status"/>.</summary>
public static class CallStatus
{
    /// <summary>Placed, not answered yet.</summary>
    public const string Queued = "queued";

    /// <summary>On the line now.</summary>
    public const string InProgress = "in_progress";

    /// <summary>Over.</summary>
    public const string Completed = "completed";

    /// <summary>It did not go through.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="Call.Direction"/>.</summary>
public static class CallDirection
{
    /// <summary>The agent called out.</summary>
    public const string Outbound = "outbound";

    /// <summary>Someone called a number of yours.</summary>
    public const string Inbound = "inbound";

    /// <summary>A browser call.</summary>
    public const string Web = "web";
}

/// <summary>Values of <see cref="CallOutcome.Value"/> and <see cref="CallOutcomeSetParams.Outcome"/>.</summary>
public static class CallOutcomes
{
    /// <summary>Something was booked.</summary>
    public const string Booked = "booked";

    /// <summary>A follow-up is needed.</summary>
    public const string FollowUp = "follow_up";

    /// <summary>Questions were answered.</summary>
    public const string Answered = "answered";

    /// <summary>The call was transferred.</summary>
    public const string Transferred = "transferred";

    /// <summary>The call was not relevant.</summary>
    public const string NotRelevant = "not_relevant";

    /// <summary>Nobody engaged.</summary>
    public const string NoEngagement = "no_engagement";
}

/// <summary>Values of <see cref="KnowledgeBaseDocument.Status"/>.</summary>
public static class DocumentStatus
{
    /// <summary>Waiting to be read.</summary>
    public const string Pending = "pending";

    /// <summary>Being indexed.</summary>
    public const string Indexing = "indexing";

    /// <summary>Agents answer from it.</summary>
    public const string Ready = "ready";

    /// <summary>It failed: see <see cref="KnowledgeBaseDocument.Error"/>.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="WebhookDelivery.Status"/>.</summary>
public static class WebhookDeliveryStatus
{
    /// <summary>Not delivered yet.</summary>
    public const string Pending = "pending";

    /// <summary>Your endpoint answered 2xx.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>Every attempt failed.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="AgentGreeting.Mode"/>.</summary>
public static class GreetingMode
{
    /// <summary>The agent speaks first.</summary>
    public const string Enabled = "enabled";

    /// <summary>The agent greets once the caller has spoken.</summary>
    public const string AfterCaller = "after_caller";

    /// <summary>No greeting.</summary>
    public const string Disabled = "disabled";
}

/// <summary>Values of <see cref="AgentPrivacy.Redaction"/>.</summary>
public static class RedactionMode
{
    /// <summary>Nothing is hidden.</summary>
    public const string Off = "off";

    /// <summary>Card details are hidden.</summary>
    public const string Pci = "pci";

    /// <summary>Every personal detail is hidden.</summary>
    public const string Full = "full";
}

/// <summary>Values of <see cref="UsageParams.GroupBy"/>.</summary>
public static class UsageGroupBy
{
    /// <summary>One line per day and component.</summary>
    public const string Day = "day";

    /// <summary>One line per agent.</summary>
    public const string Agent = "agent";
}

/// <summary>Values of <see cref="CallMuteParams.Target"/>.</summary>
public static class MuteTarget
{
    /// <summary>The agent: the caller no longer hears it, and it stops talking and replying.</summary>
    public const string Agent = "agent";

    /// <summary>The caller: the agent no longer hears them.</summary>
    public const string Caller = "caller";
}

/// <summary>Values of <see cref="CallEvent.Event"/>. New kinds can be added: skip one you do not know.</summary>
public static class CallEventType
{
    /// <summary>The call's status changed: <c>queued</c> (waiting for an answer) or <c>in_progress</c>.</summary>
    public const string CallStatus = "call.status";

    /// <summary>A turn of the transcript, or part of one (the caller's come in parts until <c>final</c>).</summary>
    public const string Transcript = "transcript";

    /// <summary>The agent's state: <c>initializing</c>, <c>idle</c>, <c>listening</c>, <c>thinking</c> or <c>speaking</c>.</summary>
    public const string AgentState = "agent.state";

    /// <summary>The agent started using a tool.</summary>
    public const string ToolStarted = "tool.started";

    /// <summary>A tool finished: <c>done</c>, <c>error</c> or <c>cancelled</c>.</summary>
    public const string ToolFinished = "tool.finished";

    /// <summary>The agent or the caller was muted or unmuted.</summary>
    public const string MuteChanged = "mute.changed";

    /// <summary>A transfer <c>started</c>, <c>completed</c> or <c>failed</c>.</summary>
    public const string CallTransfer = "call.transfer";

    /// <summary>How a command sent to the call (say, end, transfer, ...) went.</summary>
    public const string CommandResult = "command.result";

    /// <summary>The call is over: always the last event.</summary>
    public const string CallEnded = "call.ended";
}

/// <summary>Values of <see cref="Contact.Status"/>.</summary>
public static class ContactStatus
{
    /// <summary>Not dealt with yet.</summary>
    public const string New = "new";

    /// <summary>In touch.</summary>
    public const string Active = "active";

    /// <summary>Booked or paid.</summary>
    public const string Customer = "customer";

    /// <summary>Lost: it never moves out of this by itself.</summary>
    public const string Lost = "lost";
}

/// <summary>Values of <see cref="Message.Channel"/> and <see cref="ConversationReplyParams.Channel"/>.</summary>
public static class MessageChannel
{
    /// <summary>A text message.</summary>
    public const string Sms = "sms";

    /// <summary>Your website chat.</summary>
    public const string Widget = "widget";

    /// <summary>Facebook Messenger.</summary>
    public const string Facebook = "facebook";

    /// <summary>Instagram.</summary>
    public const string Instagram = "instagram";
}

/// <summary>Values of <see cref="Message.Direction"/>.</summary>
public static class MessageDirection
{
    /// <summary>They sent it to you.</summary>
    public const string Inbound = "inbound";

    /// <summary>You (or an agent, a campaign, an automatic reply) sent it.</summary>
    public const string Outbound = "outbound";
}

/// <summary>Values of <see cref="Message.Status"/>.</summary>
public static class MessageStatus
{
    /// <summary>A text you got.</summary>
    public const string Received = "received";

    /// <summary>Waiting to be sent.</summary>
    public const string Queued = "queued";

    /// <summary>Sent, not confirmed delivered yet.</summary>
    public const string Sent = "sent";

    /// <summary>Delivered to the phone.</summary>
    public const string Delivered = "delivered";

    /// <summary>It did not go through: see <see cref="Message.Error"/>.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="ConversationItem.Type"/>.</summary>
public static class ConversationItemType
{
    /// <summary>A text, website chat, Facebook or Instagram message.</summary>
    public const string Message = "message";

    /// <summary>A call.</summary>
    public const string Call = "call";

    /// <summary>A call nobody answered.</summary>
    public const string MissedCall = "missed_call";

    /// <summary>Your team's own note, never sent.</summary>
    public const string Note = "note";
}
