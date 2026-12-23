using System;
using System.Collections.Generic;

namespace NexaVoxa.Models;

/// <summary>Changes to an agent's settings for one call. Only the fields you set are sent.</summary>
public sealed class CallOverridesParams : ApiParams
{
    /// <summary>What the agent says first on this call.</summary>
    public string? WelcomeMessage { get => Get<string?>("welcome_message"); set => SetNullable("welcome_message", value); }

    /// <summary>The voice for this call.</summary>
    public string? Voice { get => Get<string?>("voice"); set => SetNullable("voice", value); }

    /// <summary>The longest this call may last, in seconds.</summary>
    public int? MaxDurationSecs { get => Get<int?>("max_duration_secs"); set => SetNullable("max_duration_secs", value); }
}

/// <summary>An outbound call. <see cref="AgentId"/> and <see cref="To"/> are required.</summary>
public sealed class CallCreateParams : ApiParams
{
    /// <summary>Creates a call; set <see cref="AgentId"/> and <see cref="To"/>.</summary>
    public CallCreateParams()
        : base("agent_id", "to")
    {
    }

    /// <summary>Required. The agent that calls.</summary>
    public long AgentId { get => Get<long>("agent_id"); set => SetOptional("agent_id", value); }

    /// <summary>Required. The number to call, in E.164: <c>+14155550100</c>.</summary>
    public string To { get => Get<string>("to"); set => SetOptional("to", value); }

    /// <summary>The trunk (one of your numbers) to call from.</summary>
    public string? FromTrunkId { get => Get<string?>("from_trunk_id"); set => SetNullable("from_trunk_id", value); }

    /// <summary>The name of the person called (the agent can use it).</summary>
    public string? ContactName { get => Get<string?>("contact_name"); set => SetNullable("contact_name", value); }

    /// <summary>Their email address.</summary>
    public string? ContactEmail { get => Get<string?>("contact_email"); set => SetNullable("contact_email", value); }

    /// <summary>Values the agent's instructions refer to, as <c>{{name}}</c>.</summary>
    public IReadOnlyDictionary<string, object?>? Variables
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("variables");
        set => SetNullable("variables", value);
    }

    /// <summary>Changes to the agent's settings for this call.</summary>
    public CallOverridesParams? Overrides { get => Get<CallOverridesParams?>("overrides"); set => SetNullable("overrides", value); }

    /// <summary>Your own data, returned on the call and in its webhook events.</summary>
    public IReadOnlyDictionary<string, object?>? Metadata
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("metadata");
        set => SetNullable("metadata", value);
    }
}

/// <summary>How a call went. <see cref="Outcome"/> is required.</summary>
public sealed class CallOutcomeSetParams : ApiParams
{
    /// <summary>Creates an outcome; set <see cref="Outcome"/>.</summary>
    public CallOutcomeSetParams()
        : base("outcome")
    {
    }

    /// <summary>
    /// Required. <c>booked</c>, <c>follow_up</c>, <c>answered</c>, <c>transferred</c>,
    /// <c>not_relevant</c> or <c>no_engagement</c> (see <see cref="CallOutcomes"/>).
    /// </summary>
    public string Outcome { get => Get<string>("outcome"); set => SetOptional("outcome", value); }

    /// <summary>A note about it.</summary>
    public string? Detail { get => Get<string?>("detail"); set => SetNullable("detail", value); }
}

/// <summary>A browser call started from your server. <see cref="AgentId"/> is required.</summary>
public sealed class WebCallCreateParams : ApiParams
{
    /// <summary>Creates a browser call; set <see cref="AgentId"/>.</summary>
    public WebCallCreateParams()
        : base("agent_id")
    {
    }

    /// <summary>Required. The agent to talk to.</summary>
    public long AgentId { get => Get<long>("agent_id"); set => SetOptional("agent_id", value); }

    /// <summary>The caller's name (the agent can use it).</summary>
    public string? ContactName { get => Get<string?>("contact_name"); set => SetNullable("contact_name", value); }

    /// <summary>Values the agent's instructions refer to, as <c>{{name}}</c>.</summary>
    public IReadOnlyDictionary<string, object?>? Variables
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("variables");
        set => SetNullable("variables", value);
    }

    /// <summary>Changes to the agent's settings for this call.</summary>
    public CallOverridesParams? Overrides { get => Get<CallOverridesParams?>("overrides"); set => SetNullable("overrides", value); }

    /// <summary>Your own data, returned on the call and in its webhook events.</summary>
    public IReadOnlyDictionary<string, object?>? Metadata
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("metadata");
        set => SetNullable("metadata", value);
    }
}

/// <summary>
/// A browser call started with a publishable key, as a web page does. <see cref="PublicKey"/> is
/// required.
/// </summary>
public sealed class BrowserCallCreateParams : ApiParams
{
    /// <summary>Creates a browser call; set <see cref="PublicKey"/>.</summary>
    public BrowserCallCreateParams()
        : base("public_key")
    {
    }

    /// <summary>Required. The agent's publishable key (<c>pk_...</c>).</summary>
    public string PublicKey { get => Get<string>("public_key"); set => SetOptional("public_key", value); }

    /// <summary>A Turnstile token, when the key requires one.</summary>
    public string? TurnstileToken { get => Get<string?>("turnstile_token"); set => SetNullable("turnstile_token", value); }

    /// <summary>Your own data, returned on the call and in its webhook events.</summary>
    public IReadOnlyDictionary<string, object?>? Metadata
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("metadata");
        set => SetNullable("metadata", value);
    }

    /// <summary>
    /// The <c>Origin</c> header to send: one of the key's <c>allowed_origins</c>, as a web page
    /// on that site would send. Not part of the body.
    /// </summary>
    public string? Origin { get; set; }
}

/// <summary>A person a campaign calls. <see cref="To"/> is required.</summary>
public sealed class CampaignContactParams : ApiParams
{
    /// <summary>Creates a contact; set <see cref="To"/>.</summary>
    public CampaignContactParams()
        : base("to")
    {
    }

    /// <summary>Required. The number to call, in E.164: <c>+14155550100</c>.</summary>
    public string To { get => Get<string>("to"); set => SetOptional("to", value); }

    /// <summary>Their name.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>Their email address.</summary>
    public string? Email { get => Get<string?>("email"); set => SetNullable("email", value); }

    /// <summary>Values the agent's instructions refer to, as <c>{{name}}</c>.</summary>
    public IReadOnlyDictionary<string, object?>? Variables
    {
        get => Get<IReadOnlyDictionary<string, object?>?>("variables");
        set => SetNullable("variables", value);
    }
}

/// <summary>
/// A campaign: a draft unless <see cref="Start"/> is true (then it starts, or is scheduled for
/// <see cref="ScheduledAt"/>). <see cref="Name"/>, <see cref="AgentId"/> and
/// <see cref="Contacts"/> are required.
/// </summary>
public sealed class CampaignCreateParams : ApiParams
{
    /// <summary>Creates a campaign; set <see cref="Name"/>, <see cref="AgentId"/> and <see cref="Contacts"/>.</summary>
    public CampaignCreateParams()
        : base("name", "agent_id", "contacts")
    {
    }

    /// <summary>Required. The campaign's name.</summary>
    public string Name { get => Get<string>("name"); set => SetOptional("name", value); }

    /// <summary>Required. The agent that calls. It must have <c>max_duration_secs</c> set.</summary>
    public long AgentId { get => Get<long>("agent_id"); set => SetOptional("agent_id", value); }

    /// <summary>Required. Who to call: 1 to 10,000 contacts.</summary>
    public IReadOnlyList<CampaignContactParams> Contacts
    {
        get => Get<IReadOnlyList<CampaignContactParams>>("contacts");
        set => SetOptional("contacts", value);
    }

    /// <summary>The trunk (one of your numbers) to call from.</summary>
    public string? FromTrunkId { get => Get<string?>("from_trunk_id"); set => SetNullable("from_trunk_id", value); }

    /// <summary>When to start, with <see cref="Start"/> true.</summary>
    public DateTimeOffset? ScheduledAt { get => Get<DateTimeOffset?>("scheduled_at"); set => SetNullable("scheduled_at", value); }

    /// <summary>The most calls at once (the API's default is 1).</summary>
    public int? MaxConcurrentCalls { get => Get<int?>("max_concurrent_calls"); set => SetOptional("max_concurrent_calls", value); }

    /// <summary>How many times an unanswered contact is called again (the API's default is 2).</summary>
    public int? MaxRetries { get => Get<int?>("max_retries"); set => SetOptional("max_retries", value); }

    /// <summary>Start it now (or at <see cref="ScheduledAt"/>) instead of saving a draft.</summary>
    public bool? Start { get => Get<bool?>("start"); set => SetOptional("start", value); }
}

/// <summary>A number of yours to add (bring your own). <see cref="PhoneNumber"/> is required.</summary>
public sealed class PhoneNumberRegisterParams : ApiParams
{
    /// <summary>Creates a registration; set <see cref="PhoneNumber"/>.</summary>
    public PhoneNumberRegisterParams()
        : base("phone_number")
    {
    }

    /// <summary>Required. The number, in E.164.</summary>
    public string PhoneNumber { get => Get<string>("phone_number"); set => SetOptional("phone_number", value); }

    /// <summary>A name for it.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>The agent that answers it.</summary>
    public long? AgentId { get => Get<long?>("agent_id"); set => SetNullable("agent_id", value); }

    /// <summary>The SIP trunk's user name.</summary>
    public string? AuthUsername { get => Get<string?>("auth_username"); set => SetNullable("auth_username", value); }

    /// <summary>The SIP trunk's password.</summary>
    public string? AuthPassword { get => Get<string?>("auth_password"); set => SetNullable("auth_password", value); }
}

/// <summary>A number to buy (see <c>PhoneNumbers.SearchAvailableAsync</c>). <see cref="PhoneNumber"/> is required.</summary>
public sealed class PhoneNumberPurchaseParams : ApiParams
{
    /// <summary>Creates a purchase; set <see cref="PhoneNumber"/>.</summary>
    public PhoneNumberPurchaseParams()
        : base("phone_number")
    {
    }

    /// <summary>Required. The number, in E.164.</summary>
    public string PhoneNumber { get => Get<string>("phone_number"); set => SetOptional("phone_number", value); }

    /// <summary>A name for it.</summary>
    public string? Label { get => Get<string?>("label"); set => SetNullable("label", value); }

    /// <summary>The agent that answers it.</summary>
    public long? AgentId { get => Get<long?>("agent_id"); set => SetNullable("agent_id", value); }
}

/// <summary>The agent a number is given to. <see cref="AgentId"/> is required.</summary>
public sealed class PhoneNumberAssignParams : ApiParams
{
    /// <summary>Creates an assignment; set <see cref="AgentId"/>.</summary>
    public PhoneNumberAssignParams()
        : base("agent_id")
    {
    }

    /// <summary>Required. The agent that answers the number.</summary>
    public long AgentId { get => Get<long>("agent_id"); set => SetOptional("agent_id", value); }
}

/// <summary>A knowledge base. <see cref="Name"/> is required.</summary>
public sealed class KnowledgeBaseCreateParams : ApiParams
{
    /// <summary>Creates a knowledge base; set <see cref="Name"/>.</summary>
    public KnowledgeBaseCreateParams()
        : base("name")
    {
    }

    /// <summary>Required. Its name.</summary>
    public string Name { get => Get<string>("name"); set => SetOptional("name", value); }

    /// <summary>Text to start it with.</summary>
    public string? Text { get => Get<string?>("text"); set => SetNullable("text", value); }

    /// <summary>Web pages to start it with.</summary>
    public IReadOnlyList<string>? Urls { get => Get<IReadOnlyList<string>?>("urls"); set => SetNullable("urls", value); }
}

/// <summary>A document to add: text or a web page (set one of <see cref="Text"/> and <see cref="Url"/>).</summary>
public sealed class DocumentAddParams : ApiParams
{
    /// <summary>The text.</summary>
    public string? Text { get => Get<string?>("text"); set => SetNullable("text", value); }

    /// <summary>The web page to read.</summary>
    public string? Url { get => Get<string?>("url"); set => SetNullable("url", value); }

    /// <summary>Its title.</summary>
    public string? Title { get => Get<string?>("title"); set => SetNullable("title", value); }

    /// <summary>Your id for it: adding a document with the same id replaces it.</summary>
    public string? DocId { get => Get<string?>("doc_id"); set => SetNullable("doc_id", value); }
}

/// <summary>The form fields sent with an uploaded file. A field left null is not sent.</summary>
public sealed class DocumentUploadParams
{
    /// <summary>The document's title (the file name when null).</summary>
    public string? Title { get; set; }

    /// <summary>Your id for it: uploading a document with the same id replaces it.</summary>
    public string? DocId { get; set; }
}

/// <summary>A webhook endpoint. <see cref="Url"/> is required.</summary>
public sealed class WebhookEndpointCreateParams : ApiParams
{
    /// <summary>Creates an endpoint; set <see cref="Url"/>.</summary>
    public WebhookEndpointCreateParams()
        : base("url")
    {
    }

    /// <summary>Required. Where deliveries go: a public <c>https://</c> URL.</summary>
    public string Url { get => Get<string>("url"); set => SetOptional("url", value); }

    /// <summary>The events to send (<c>*</c> for all, now and later); see <c>Webhooks.ListEventTypesAsync</c>.</summary>
    public IReadOnlyList<string>? Events { get => Get<IReadOnlyList<string>?>("events"); set => SetOptional("events", value); }

    /// <summary>A note about it.</summary>
    public string? Description { get => Get<string?>("description"); set => SetNullable("description", value); }
}

/// <summary>Changes to a webhook endpoint. Only the fields you set change.</summary>
public sealed class WebhookEndpointUpdateParams : ApiParams
{
    /// <summary>Where deliveries go.</summary>
    public string? Url { get => Get<string?>("url"); set => SetNullable("url", value); }

    /// <summary>The events to send.</summary>
    public IReadOnlyList<string>? Events { get => Get<IReadOnlyList<string>?>("events"); set => SetNullable("events", value); }

    /// <summary>Whether deliveries are sent.</summary>
    public bool? Enabled { get => Get<bool?>("enabled"); set => SetNullable("enabled", value); }

    /// <summary>A note about it.</summary>
    public string? Description { get => Get<string?>("description"); set => SetNullable("description", value); }
}

/// <summary>A payment link for adding credit. <see cref="AmountCents"/> is required.</summary>
public sealed class TopUpLinkCreateParams : ApiParams
{
    /// <summary>Creates a link; set <see cref="AmountCents"/>.</summary>
    public TopUpLinkCreateParams()
        : base("amount_cents")
    {
    }

    /// <summary>Required. How much to add, in cents.</summary>
    public long AmountCents { get => Get<long>("amount_cents"); set => SetOptional("amount_cents", value); }
}

/// <summary>Changes to a number. Only the fields you set change.</summary>
public sealed class PhoneNumberUpdateParams : ApiParams
{
    /// <summary>A new label, up to 64 characters (not blank). Responses show it with your user id in front.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>
    /// Your server (a public <c>https://</c> address) that each inbound call first asks which
    /// agent answers and with what variables. The first time it is set, the answer carries
    /// <see cref="PhoneNumber.InboundConfigSecret"/>, shown only once. Null turns it off and
    /// forgets the secret.
    /// </summary>
    public string? InboundConfigUrl { get => Get<string?>("inbound_config_url"); set => SetNullable("inbound_config_url", value); }
}

/// <summary>The sample call sent to a number's inbound config webhook.</summary>
public sealed class InboundConfigTestParams : ApiParams
{
    /// <summary>The caller's number, in E.164. Left unset: an example number; null: a caller who hides their number.</summary>
    public string? From { get => Get<string?>("from"); set => SetNullable("from", value); }
}

/// <summary>
/// An outbound SIP trunk. <see cref="Name"/>, <see cref="Address"/> and
/// <see cref="PhoneNumber"/> are required.
/// </summary>
public sealed class SipTrunkCreateParams : ApiParams
{
    /// <summary>Creates a trunk; set <see cref="Name"/>, <see cref="Address"/> and <see cref="PhoneNumber"/>.</summary>
    public SipTrunkCreateParams()
        : base("name", "address", "phone_number")
    {
    }

    /// <summary>Required. A label, e.g. <c>Main line</c>.</summary>
    public string Name { get => Get<string>("name"); set => SetOptional("name", value); }

    /// <summary>
    /// Required. Your provider's SIP host, with a port if it needs one:
    /// <c>example.pstn.twilio.com</c> or <c>sip.example.com:5061</c>. No <c>sip:</c> in front.
    /// </summary>
    public string Address { get => Get<string>("address"); set => SetOptional("address", value); }

    /// <summary>Required. The number calls are placed from, in E.164: one your provider lets this trunk use.</summary>
    public string PhoneNumber { get => Get<string>("phone_number"); set => SetOptional("phone_number", value); }

    /// <summary>The user name your provider expects, if it asks for one. Set it with <see cref="AuthPassword"/>.</summary>
    public string? AuthUsername { get => Get<string?>("auth_username"); set => SetNullable("auth_username", value); }

    /// <summary>The password that goes with <see cref="AuthUsername"/>. Never returned.</summary>
    public string? AuthPassword { get => Get<string?>("auth_password"); set => SetNullable("auth_password", value); }
}

/// <summary>Who to mute or unmute on a live call.</summary>
public sealed class CallMuteParams : ApiParams
{
    /// <summary>
    /// <c>agent</c> (the default: the agent stops talking and replying) or <c>caller</c> (the
    /// agent no longer hears the caller). See <see cref="MuteTarget"/>.
    /// </summary>
    public string? Target { get => Get<string?>("target"); set => SetOptional("target", value); }
}

/// <summary>What the agent says on a live call. <see cref="Text"/> is required.</summary>
public sealed class CallSayParams : ApiParams
{
    /// <summary>Creates a line to say; set <see cref="Text"/>.</summary>
    public CallSayParams()
        : base("text")
    {
    }

    /// <summary>Required. The words to say, in the agent's own voice: 1 to 1,000 characters.</summary>
    public string Text { get => Get<string>("text"); set => SetOptional("text", value); }

    /// <summary>Stop what the agent is saying and say this now. By default it waits its turn.</summary>
    public bool? Interrupt { get => Get<bool?>("interrupt"); set => SetOptional("interrupt", value); }

    /// <summary>Hang up once this has been said.</summary>
    public bool? EndAfter { get => Get<bool?>("end_after"); set => SetOptional("end_after", value); }
}

/// <summary>Where to transfer a live call. <see cref="To"/> is required.</summary>
public sealed class CallTransferParams : ApiParams
{
    /// <summary>Creates a transfer; set <see cref="To"/>.</summary>
    public CallTransferParams()
        : base("to")
    {
    }

    /// <summary>
    /// Required. Where to send the caller: an E.164 number (<c>+14155550123</c>) or a SIP address
    /// (<c>sip:sales@example.com</c>).
    /// </summary>
    public string To { get => Get<string>("to"); set => SetOptional("to", value); }

    /// <summary>What the agent says first, e.g. "I'll put you through to sales now." Without it, not a word.</summary>
    public string? Message { get => Get<string?>("message"); set => SetNullable("message", value); }
}

/// <summary>A text message. <see cref="To"/> and <see cref="Body"/> are required.</summary>
public sealed class MessageSendParams : ApiParams
{
    /// <summary>Creates a text; set <see cref="To"/> and <see cref="Body"/>.</summary>
    public MessageSendParams()
        : base("to", "body")
    {
    }

    /// <summary>Required. The number to text, in E.164: <c>+14155550123</c>.</summary>
    public string To { get => Get<string>("to"); set => SetOptional("to", value); }

    /// <summary>Required. What to say, 1 to 1,600 characters. Twilio splits a long text into parts and charges each.</summary>
    public string Body { get => Get<string>("body"); set => SetOptional("body", value); }
}

/// <summary>A contact to add: set <see cref="Phone"/>, <see cref="Email"/> or both.</summary>
public sealed class ContactCreateParams : ApiParams
{
    /// <summary>Their number, in E.164: <c>+14155550123</c>. It can't be changed later.</summary>
    public string? Phone { get => Get<string?>("phone"); set => SetNullable("phone", value); }

    /// <summary>Their email address (stored in lower case).</summary>
    public string? Email { get => Get<string?>("email"); set => SetNullable("email", value); }

    /// <summary>Their name, as you want to see it.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>Anything to remember about them, up to 10,000 characters.</summary>
    public string? Notes { get => Get<string?>("notes"); set => SetNullable("notes", value); }

    /// <summary>Labels of your own: up to 20, of up to 32 characters each. Repeats (ignoring case) are dropped.</summary>
    public IReadOnlyList<string>? Tags { get => Get<IReadOnlyList<string>?>("tags"); set => SetOptional("tags", value); }
}

/// <summary>Changes to a contact. Only the fields you set change; the phone number can't.</summary>
public sealed class ContactUpdateParams : ApiParams
{
    /// <summary>What to call them; null clears it.</summary>
    public string? Name { get => Get<string?>("name"); set => SetNullable("name", value); }

    /// <summary>Their email address; null clears it. One that is on another contact is a 409.</summary>
    public string? Email { get => Get<string?>("email"); set => SetNullable("email", value); }

    /// <summary>Replaces the notes; null clears them.</summary>
    public string? Notes { get => Get<string?>("notes"); set => SetNullable("notes", value); }

    /// <summary>Replaces all the tags; an empty list or null clears them.</summary>
    public IReadOnlyList<string>? Tags { get => Get<IReadOnlyList<string>?>("tags"); set => SetNullable("tags", value); }

    /// <summary>
    /// <c>new</c>, <c>active</c>, <c>customer</c> or <c>lost</c> (see <see cref="ContactStatus"/>);
    /// the API refuses null. It also moves by itself: to <c>active</c> when they get in touch
    /// again, to <c>customer</c> when a call is booked or a payment is paid, never out of
    /// <c>lost</c>.
    /// </summary>
    public string? Status { get => Get<string?>("status"); set => SetNullable("status", value); }
}

/// <summary>How far to mark a conversation read.</summary>
public sealed class ConversationReadParams : ApiParams
{
    /// <summary>
    /// Mark read up to this time: the conversation's <see cref="Conversation.ReadUpTo"/>, so that
    /// something that arrived since you read it stays unread. Left unset: now.
    /// </summary>
    public DateTimeOffset? UpTo { get => Get<DateTimeOffset?>("up_to"); set => SetNullable("up_to", value); }
}

/// <summary>A reply in a conversation. <see cref="Body"/> is required.</summary>
public sealed class ConversationReplyParams : ApiParams
{
    /// <summary>Creates a reply; set <see cref="Body"/>.</summary>
    public ConversationReplyParams()
        : base("body")
    {
    }

    /// <summary>Required. What to say, 1 to 1,600 characters (Instagram takes 1,000 bytes).</summary>
    public string Body { get => Get<string>("body"); set => SetOptional("body", value); }

    /// <summary>
    /// <c>sms</c>, <c>widget</c> (your website chat), <c>facebook</c> or <c>instagram</c> (see
    /// <see cref="MessageChannel"/>). Left unset: the conversation's
    /// <see cref="Conversation.DefaultChannel"/>.
    /// </summary>
    public string? Channel { get => Get<string?>("channel"); set => SetNullable("channel", value); }
}
