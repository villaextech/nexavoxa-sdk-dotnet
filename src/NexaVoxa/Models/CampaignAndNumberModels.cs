using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexaVoxa.Core;

namespace NexaVoxa.Models;

/// <summary>How far a campaign has got, by contact.</summary>
public sealed record CampaignProgress : NexaVoxaModel
{
    /// <summary>Every contact.</summary>
    [JsonPropertyName("total")]
    public int? Total { get; init; }

    /// <summary>Not called yet.</summary>
    [JsonPropertyName("queued")]
    public int? Queued { get; init; }

    /// <summary>On a call now.</summary>
    [JsonPropertyName("in_progress")]
    public int? InProgress { get; init; }

    /// <summary>Done.</summary>
    [JsonPropertyName("completed")]
    public int? Completed { get; init; }

    /// <summary>Not reached.</summary>
    [JsonPropertyName("failed")]
    public int? Failed { get; init; }

    /// <summary>Not called because the campaign was cancelled.</summary>
    [JsonPropertyName("cancelled")]
    public int? Cancelled { get; init; }
}

/// <summary>A campaign: one agent calling a list of contacts.</summary>
public sealed record Campaign : NexaVoxaModel
{
    /// <summary>The campaign's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public long Id { get; init; }

    /// <summary>The object type: <c>campaign</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The campaign's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The agent that calls.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The trunk calls go out on.</summary>
    [JsonPropertyName("from_trunk_id")]
    public string? FromTrunkId { get; init; }

    /// <summary>The campaign's status, e.g. <c>draft</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>When it starts.</summary>
    [JsonPropertyName("scheduled_at")]
    public DateTimeOffset? ScheduledAt { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>The most calls at once.</summary>
    [JsonPropertyName("max_concurrent_calls")]
    public int? MaxConcurrentCalls { get; init; }

    /// <summary>How many times a contact not reached is called again.</summary>
    [JsonPropertyName("max_retries")]
    public int? MaxRetries { get; init; }

    /// <summary>Whether its calls are simulated (sandbox).</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }

    /// <summary>How far it has got.</summary>
    [JsonPropertyName("progress")]
    public CampaignProgress? Progress { get; init; }
}

/// <summary>One contact of a campaign and how it went.</summary>
public sealed record CampaignResult : NexaVoxaModel
{
    /// <summary>The contact's number.</summary>
    [JsonPropertyName("to")]
    [JsonRequired]
    public string To { get; init; } = string.Empty;

    /// <summary>The contact's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>How it went.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>How many times the contact was called.</summary>
    [JsonPropertyName("attempts")]
    public int? Attempts { get; init; }

    /// <summary>The last call.</summary>
    [JsonPropertyName("call_id")]
    public string? CallId { get; init; }

    /// <summary>What the call achieved (see <see cref="CallOutcomes"/>).</summary>
    [JsonPropertyName("outcome")]
    public string? Outcome { get; init; }

    /// <summary>When the contact was last called.</summary>
    [JsonPropertyName("last_attempt_at")]
    public DateTimeOffset? LastAttemptAt { get; init; }

    private protected override void CheckRequired()
    {
        if (To is null)
        {
            Missing("to");
        }
    }
}

/// <summary>An inbound number (a SIP trunk) and the agent its calls reach.</summary>
public sealed record PhoneNumber : NexaVoxaModel
{
    /// <summary>The trunk's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>phone_number</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The numbers, in E.164.</summary>
    [JsonPropertyName("numbers")]
    public IReadOnlyList<string>? Numbers { get; init; }

    /// <summary>The number's name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The agent its calls reach.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The LiveKit dispatch rule.</summary>
    [JsonPropertyName("dispatch_rule_id")]
    public string? DispatchRuleId { get; init; }

    /// <summary>Where to point your SIP provider.</summary>
    [JsonPropertyName("sip_uri")]
    public string? SipUri { get; init; }

    /// <summary>The carrier.</summary>
    [JsonPropertyName("provider")]
    public string? Provider { get; init; }

    /// <summary>The number's status.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>When it last took a call.</summary>
    [JsonPropertyName("last_inbound_at")]
    public DateTimeOffset? LastInboundAt { get; init; }

    /// <summary>
    /// Your server that each inbound call first asks which agent answers (the inbound config
    /// webhook), or null when it is off. Set it with <c>PhoneNumbers.UpdateAsync</c>.
    /// </summary>
    [JsonPropertyName("inbound_config_url")]
    public string? InboundConfigUrl { get; init; }

    /// <summary>Why the inbound config webhook last failed (the number's own agent answered instead).</summary>
    [JsonPropertyName("inbound_config_last_error")]
    public string? InboundConfigLastError { get; init; }

    /// <summary>When the inbound config webhook last failed.</summary>
    [JsonPropertyName("inbound_config_last_error_at")]
    public DateTimeOffset? InboundConfigLastErrorAt { get; init; }

    /// <summary>
    /// The secret (<c>whsec_...</c>) that signs the inbound config webhook's requests. Returned
    /// only once: by the <c>PhoneNumbers.UpdateAsync</c> that first sets
    /// <see cref="InboundConfigUrl"/>, and by <c>PhoneNumbers.RotateInboundConfigSecretAsync</c>.
    /// Store it. <c>ToString()</c> shows it as <c>whsec_...</c>.
    /// </summary>
    [JsonPropertyName("inbound_config_secret")]
    public string? InboundConfigSecret { get; init; }

    /// <summary>Prints the fields, with <see cref="InboundConfigSecret"/> masked.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Id = ").Append(Id)
            .Append(", Object = ").Append(Object)
            .Append(", Numbers = ").Append((object?)Numbers)
            .Append(", Name = ").Append(Name)
            .Append(", AgentId = ").Append((object?)AgentId)
            .Append(", DispatchRuleId = ").Append(DispatchRuleId)
            .Append(", SipUri = ").Append(SipUri)
            .Append(", Provider = ").Append(Provider)
            .Append(", Status = ").Append(Status)
            .Append(", LastInboundAt = ").Append((object?)LastInboundAt)
            .Append(", InboundConfigUrl = ").Append(InboundConfigUrl)
            .Append(", InboundConfigLastError = ").Append(InboundConfigLastError)
            .Append(", InboundConfigLastErrorAt = ").Append((object?)InboundConfigLastErrorAt)
            .Append(", InboundConfigSecret = ").Append(Masked.Secret(InboundConfigSecret));
        return true;
    }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>Your inbound numbers.</summary>
public sealed record PhoneNumberList : ListObject<PhoneNumber>;

/// <summary>What a number can do.</summary>
public sealed record NumberCapabilities : NexaVoxaModel
{
    /// <summary>Calls.</summary>
    [JsonPropertyName("voice")]
    public bool? Voice { get; init; }

    /// <summary>Texts.</summary>
    [JsonPropertyName("sms")]
    public bool? Sms { get; init; }
}

/// <summary>A number you can buy.</summary>
public sealed record AvailablePhoneNumber : NexaVoxaModel
{
    /// <summary>The number, in E.164.</summary>
    [JsonPropertyName("phone_number")]
    [JsonRequired]
    public string PhoneNumber { get; init; } = string.Empty;

    /// <summary>The number, formatted for people.</summary>
    [JsonPropertyName("friendly_name")]
    public string? FriendlyName { get; init; }

    /// <summary>The town.</summary>
    [JsonPropertyName("locality")]
    public string? Locality { get; init; }

    /// <summary>The region.</summary>
    [JsonPropertyName("region")]
    public string? Region { get; init; }

    /// <summary>The country, ISO 3166 alpha-2.</summary>
    [JsonPropertyName("iso_country")]
    public string? IsoCountry { get; init; }

    /// <summary>What it can do.</summary>
    [JsonPropertyName("capabilities")]
    public NumberCapabilities? Capabilities { get; init; }

    private protected override void CheckRequired()
    {
        if (PhoneNumber is null)
        {
            Missing("phone_number");
        }
    }
}

/// <summary>Numbers you can buy.</summary>
public sealed record AvailablePhoneNumberList : ListObject<AvailablePhoneNumber>;

/// <summary>
/// A bought number. <see cref="Wired"/> false: it is yours, point it at <see cref="SipUri"/>
/// yourself. <see cref="RoutingError"/> set: it is yours but not routed to the agent yet.
/// </summary>
public sealed record PurchasedPhoneNumber : NexaVoxaModel
{
    /// <summary>The number, in E.164.</summary>
    [JsonPropertyName("phone_number")]
    public string? PhoneNumber { get; init; }

    /// <summary>The number's id at Twilio.</summary>
    [JsonPropertyName("twilio_sid")]
    public string? TwilioSid { get; init; }

    /// <summary>The trunk made for it.</summary>
    [JsonPropertyName("sip_trunk_id")]
    public string? SipTrunkId { get; init; }

    /// <summary>Where calls to it are sent.</summary>
    [JsonPropertyName("sip_uri")]
    public string? SipUri { get; init; }

    /// <summary>Whether it was wired up for you.</summary>
    [JsonPropertyName("wired")]
    public bool? Wired { get; init; }

    /// <summary>Why it could not be wired up.</summary>
    [JsonPropertyName("wiring_error")]
    public string? WiringError { get; init; }

    /// <summary>The agent its calls reach.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>Why it is not routed to the agent yet.</summary>
    [JsonPropertyName("routing_error")]
    public string? RoutingError { get; init; }
}

/// <summary>Whether texts to one number come back to your inbox.</summary>
public sealed record ReplyNumberStatus : NexaVoxaModel
{
    /// <summary>The number, in E.164.</summary>
    [JsonPropertyName("number")]
    public string? Number { get; init; }

    /// <summary>The number, formatted for people.</summary>
    [JsonPropertyName("display")]
    public string? Display { get; init; }

    /// <summary>Whether it is on your Twilio account.</summary>
    [JsonPropertyName("onTwilio")]
    public bool? OnTwilio { get; init; }

    /// <summary>Whether replies come to your inbox.</summary>
    [JsonPropertyName("repliesOn")]
    public bool? RepliesOn { get; init; }
}

/// <summary>Whether texts to your numbers come back to your inbox.</summary>
public sealed record ReplyStatus : NexaVoxaModel
{
    /// <summary>Whether a Twilio account is connected.</summary>
    [JsonPropertyName("twilioConnected")]
    public bool? TwilioConnected { get; init; }

    /// <summary>Whether the Twilio connection needs to be made again.</summary>
    [JsonPropertyName("needsReconnect")]
    public bool? NeedsReconnect { get; init; }

    /// <summary>Whether replies can be turned on.</summary>
    [JsonPropertyName("available")]
    public bool? Available { get; init; }

    /// <summary>One entry per number asked about.</summary>
    [JsonPropertyName("items")]
    public IReadOnlyList<ReplyNumberStatus>? Items { get; init; }
}

/// <summary>What <c>PhoneNumbers.EnableRepliesAsync</c> did.</summary>
public sealed record EnableRepliesResult : NexaVoxaModel
{
    /// <summary>The number, in E.164.</summary>
    [JsonPropertyName("number")]
    public string? Number { get; init; }

    /// <summary>The number, formatted for people.</summary>
    [JsonPropertyName("display")]
    public string? Display { get; init; }

    /// <summary>Whether it is on your Twilio account.</summary>
    [JsonPropertyName("onTwilio")]
    public bool? OnTwilio { get; init; }

    /// <summary>Whether replies come to your inbox now.</summary>
    [JsonPropertyName("repliesOn")]
    public bool? RepliesOn { get; init; }

    /// <summary>Whether anything changed.</summary>
    [JsonPropertyName("changed")]
    public bool? Changed { get; init; }
}

/// <summary>
/// What your inbound config webhook answered to a sample call (<c>PhoneNumbers.TestInboundConfigAsync</c>),
/// and what would have happened. No call was placed.
/// </summary>
public sealed record InboundConfigTestResult : NexaVoxaModel
{
    /// <summary>The object type: <c>inbound_config_test</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Whether your server's answer would be used.</summary>
    [JsonPropertyName("ok")]
    public bool? Ok { get; init; }

    /// <summary>Why not, when <see cref="Ok"/> is false: the number's own agent would answer instead.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }

    /// <summary>The agent that would answer.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The caller's name your server gave.</summary>
    [JsonPropertyName("contact_name")]
    public string? ContactName { get; init; }

    /// <summary>The variables your server gave.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>The agent settings your server changed for the call.</summary>
    [JsonPropertyName("overrides")]
    public IReadOnlyDictionary<string, JsonElement>? Overrides { get; init; }

    /// <summary>The HTTP status your server answered with; null when it did not answer.</summary>
    [JsonPropertyName("response_status")]
    public int? ResponseStatus { get; init; }

    /// <summary>How long your server took, in milliseconds.</summary>
    [JsonPropertyName("duration_ms")]
    public int? DurationMs { get; init; }

    /// <summary>The signed request sent to your server (<c>inbound_config.requested</c>, with <c>data.test</c> true).</summary>
    [JsonPropertyName("request")]
    public WebhookEvent? Request { get; init; }
}

/// <summary>An outbound SIP trunk: a line at your SIP provider that agents call out on.</summary>
public sealed record SipTrunk : NexaVoxaModel
{
    /// <summary>The trunk's id (<c>ST_...</c>): pass it as <c>FromTrunkId</c> to place calls on it.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>sip_trunk</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Its label.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>Your provider's SIP host (and port).</summary>
    [JsonPropertyName("address")]
    public string? Address { get; init; }

    /// <summary>The numbers calls are placed from, in E.164.</summary>
    [JsonPropertyName("numbers")]
    public IReadOnlyList<string>? Numbers { get; init; }

    /// <summary>The user name your provider expects.</summary>
    [JsonPropertyName("auth_username")]
    public string? AuthUsername { get; init; }

    /// <summary>Whether it has a password. The password itself is never returned.</summary>
    [JsonPropertyName("has_password")]
    public bool? HasPassword { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>Your outbound SIP trunks.</summary>
public sealed record SipTrunkList : ListObject<SipTrunk>;
