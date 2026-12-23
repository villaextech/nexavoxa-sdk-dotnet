using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexaVoxa.Core;

namespace NexaVoxa.Models;

/// <summary>What a call achieved.</summary>
public sealed record CallOutcome : NexaVoxaModel
{
    /// <summary>
    /// <c>booked</c>, <c>follow_up</c>, <c>answered</c>, <c>transferred</c>, <c>not_relevant</c>
    /// or <c>no_engagement</c> (see <see cref="CallOutcomes"/>).
    /// </summary>
    [JsonPropertyName("value")]
    public string? Value { get; init; }

    /// <summary>One short line about it.</summary>
    [JsonPropertyName("detail")]
    public string? Detail { get; init; }

    /// <summary><c>model</c> (the agent's own classification) or <c>owner</c> (set through the API).</summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>When it was set.</summary>
    [JsonPropertyName("set_at")]
    public DateTimeOffset? SetAt { get; init; }
}

/// <summary>One turn of a call's transcript.</summary>
public sealed record TranscriptEntry : NexaVoxaModel
{
    /// <summary><c>assistant</c> (the agent) or <c>user</c> (the other party).</summary>
    [JsonPropertyName("role")]
    public string? Role { get; init; }

    /// <summary>What was said.</summary>
    [JsonPropertyName("content")]
    public string? Content { get; init; }

    /// <summary>When it was said.</summary>
    [JsonPropertyName("at")]
    public DateTimeOffset? At { get; init; }
}

/// <summary>A sentiment score for a stretch of a call.</summary>
public sealed record SentimentScore : NexaVoxaModel
{
    /// <summary>The sentiment, e.g. <c>positive</c>.</summary>
    [JsonPropertyName("label")]
    public string? Label { get; init; }

    /// <summary>The score.</summary>
    [JsonPropertyName("score")]
    public double? Score { get; init; }

    /// <summary>The text it scores.</summary>
    [JsonPropertyName("text")]
    public string? Text { get; init; }

    /// <summary>Why.</summary>
    [JsonPropertyName("reason")]
    public string? Reason { get; init; }

    /// <summary>Seconds into the call.</summary>
    [JsonPropertyName("t_offset")]
    public double? TOffset { get; init; }
}

/// <summary>Values collected during a call.</summary>
public sealed record CapturedData : NexaVoxaModel
{
    /// <summary>The record's id.</summary>
    [JsonPropertyName("id")]
    public long? Id { get; init; }

    /// <summary>The record's status.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>The values, by capture field key.</summary>
    [JsonPropertyName("data")]
    public IReadOnlyDictionary<string, JsonElement>? Data { get; init; }

    /// <summary>When they were captured.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }
}

/// <summary>One line of what a call cost.</summary>
public sealed record CallCostLine : NexaVoxaModel
{
    /// <summary>What was charged for.</summary>
    [JsonPropertyName("component")]
    public string? Component { get; init; }

    /// <summary>How much of it.</summary>
    [JsonPropertyName("units")]
    public double? Units { get; init; }

    /// <summary>The unit, e.g. <c>minute</c>.</summary>
    [JsonPropertyName("unit")]
    public string? Unit { get; init; }

    /// <summary>The charge, in cents.</summary>
    [JsonPropertyName("cents")]
    public decimal? Cents { get; init; }
}

/// <summary>What a call cost.</summary>
public sealed record CallCost : NexaVoxaModel
{
    /// <summary>The total, in cents.</summary>
    [JsonPropertyName("total_cents")]
    public decimal? TotalCents { get; init; }

    /// <summary>The currency, e.g. <c>usd</c>.</summary>
    [JsonPropertyName("currency")]
    public string? Currency { get; init; }

    /// <summary>Whether it has been charged.</summary>
    [JsonPropertyName("billed")]
    public bool? Billed { get; init; }

    /// <summary>The lines.</summary>
    [JsonPropertyName("breakdown")]
    public IReadOnlyList<CallCostLine>? Breakdown { get; init; }
}

/// <summary>
/// A phone or browser call. Lists carry the summary fields; <c>Calls.GetAsync</c> adds
/// <see cref="Summary"/>, <see cref="Sentiment"/>, <see cref="Transcript"/>,
/// <see cref="Captured"/>, <see cref="Cost"/>, <see cref="ContactName"/>,
/// <see cref="Variables"/> and <see cref="Overrides"/>.
/// </summary>
public sealed record Call : NexaVoxaModel
{
    /// <summary>The call's id, <c>call_...</c>.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>call</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary><c>queued</c>, <c>in_progress</c>, <c>completed</c> or <c>failed</c> (see <see cref="CallStatus"/>).</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary><c>outbound</c>, <c>inbound</c> or <c>web</c> (see <see cref="CallDirection"/>).</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }

    /// <summary>The agent on the call.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The other party's number.</summary>
    [JsonPropertyName("to")]
    public string? To { get; init; }

    /// <summary>The trunk the call went out on.</summary>
    [JsonPropertyName("from_trunk_id")]
    public string? FromTrunkId { get; init; }

    /// <summary>The LiveKit room.</summary>
    [JsonPropertyName("room_name")]
    public string? RoomName { get; init; }

    /// <summary>When it was answered.</summary>
    [JsonPropertyName("started_at")]
    public DateTimeOffset? StartedAt { get; init; }

    /// <summary>When it ended.</summary>
    [JsonPropertyName("ended_at")]
    public DateTimeOffset? EndedAt { get; init; }

    /// <summary>How long it lasted, in seconds.</summary>
    [JsonPropertyName("duration_secs")]
    public double? DurationSecs { get; init; }

    /// <summary>What it cost, in cents.</summary>
    [JsonPropertyName("cost_cents")]
    public decimal? CostCents { get; init; }

    /// <summary>Whether there is a recording (see <c>Calls.GetRecordingAsync</c>).</summary>
    [JsonPropertyName("has_recording")]
    public bool? HasRecording { get; init; }

    /// <summary>What it achieved.</summary>
    [JsonPropertyName("outcome")]
    public CallOutcome? Outcome { get; init; }

    /// <summary>Why it ended.</summary>
    [JsonPropertyName("disconnect_reason")]
    public string? DisconnectReason { get; init; }

    /// <summary>What went wrong, for a failed call.</summary>
    [JsonPropertyName("error")]
    public string? Error { get; init; }

    /// <summary>Your own data, as you passed it.</summary>
    [JsonPropertyName("metadata")]
    public IReadOnlyDictionary<string, JsonElement>? Metadata { get; init; }

    /// <summary>When it was placed.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>A summary of the call.</summary>
    [JsonPropertyName("summary")]
    public string? Summary { get; init; }

    /// <summary>Sentiment over the call.</summary>
    [JsonPropertyName("sentiment")]
    public IReadOnlyList<SentimentScore>? Sentiment { get; init; }

    /// <summary>What was said.</summary>
    [JsonPropertyName("transcript")]
    public IReadOnlyList<TranscriptEntry>? Transcript { get; init; }

    /// <summary>Values collected during the call.</summary>
    [JsonPropertyName("captured")]
    public IReadOnlyList<CapturedData>? Captured { get; init; }

    /// <summary>What it cost, line by line.</summary>
    [JsonPropertyName("cost")]
    public CallCost? Cost { get; init; }

    /// <summary>The other party's name.</summary>
    [JsonPropertyName("contact_name")]
    public string? ContactName { get; init; }

    /// <summary>The values the agent's prompt was filled in with.</summary>
    [JsonPropertyName("variables")]
    public IReadOnlyDictionary<string, JsonElement>? Variables { get; init; }

    /// <summary>The agent settings changed for this call.</summary>
    [JsonPropertyName("overrides")]
    public IReadOnlyDictionary<string, JsonElement>? Overrides { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>What <c>Calls.EraseAsync</c> removed. The call record and its cost are kept.</summary>
public sealed record CallErasure : NexaVoxaModel
{
    /// <summary>The call's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>call</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Whether what was said is gone.</summary>
    [JsonPropertyName("erased")]
    public bool? Erased { get; init; }

    /// <summary>How many recordings were deleted.</summary>
    [JsonPropertyName("recordings")]
    public int? Recordings { get; init; }

    /// <summary>How many webhook deliveries were deleted.</summary>
    [JsonPropertyName("deliveries")]
    public int? Deliveries { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>A short-lived link to a call's recording. Fetch it before <see cref="ExpiresAt"/>.</summary>
public sealed record CallRecording : NexaVoxaModel
{
    /// <summary>The object type: <c>recording</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The call.</summary>
    [JsonPropertyName("call_id")]
    public string? CallId { get; init; }

    /// <summary>
    /// The download link. It is signed: anyone with it can fetch the recording until
    /// <see cref="ExpiresAt"/>, so <c>ToString()</c> leaves out its query.
    /// </summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>When the link stops working.</summary>
    [JsonPropertyName("expires_at")]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>The file's type.</summary>
    [JsonPropertyName("content_type")]
    public string? ContentType { get; init; }

    /// <summary>Prints the fields, with the signature in <see cref="Url"/> masked.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Object = ").Append(Object)
            .Append(", CallId = ").Append(CallId)
            .Append(", Url = ").Append(Masked.Link(Url))
            .Append(", ExpiresAt = ").Append((object?)ExpiresAt)
            .Append(", ContentType = ").Append(ContentType);
        return true;
    }
}

/// <summary>A browser call: join LiveKit room <see cref="RoomName"/> at <see cref="Url"/> with <see cref="Token"/>.</summary>
public sealed record WebCall : NexaVoxaModel
{
    /// <summary>The call's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>call</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary><c>web</c>.</summary>
    [JsonPropertyName("direction")]
    public string? Direction { get; init; }

    /// <summary>The call's status.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>The agent on the call.</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>The LiveKit server to join. Null with a sandbox key.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>The join token. Null with a sandbox key. <c>ToString()</c> shows it as <c>***</c>.</summary>
    [JsonPropertyName("token")]
    public string? Token { get; init; }

    /// <summary>When the token expires.</summary>
    [JsonPropertyName("expires_at")]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>The LiveKit room.</summary>
    [JsonPropertyName("room_name")]
    public string? RoomName { get; init; }

    /// <summary>Whether this is a simulated (sandbox) call.</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }

    /// <summary>Prints the fields, with <see cref="Token"/> masked.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Id = ").Append(Id)
            .Append(", Object = ").Append(Object)
            .Append(", Direction = ").Append(Direction)
            .Append(", Status = ").Append(Status)
            .Append(", AgentId = ").Append((object?)AgentId)
            .Append(", Url = ").Append(Url)
            .Append(", Token = ").Append(Masked.Secret(Token))
            .Append(", ExpiresAt = ").Append((object?)ExpiresAt)
            .Append(", RoomName = ").Append(RoomName)
            .Append(", Sandbox = ").Append((object?)Sandbox);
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

/// <summary>
/// What a live call control (<c>Calls.EndAsync</c>, <c>MuteAsync</c>, <c>UnmuteAsync</c>,
/// <c>SayAsync</c>, <c>TransferAsync</c>) did. <see cref="Status"/> is <c>done</c> for a mute or
/// unmute and <c>started</c> for the others: how they went comes as events on
/// <c>Calls.StreamEventsAsync</c> (<c>command.result</c>, <c>call.transfer</c>).
/// </summary>
public sealed record CallAction : NexaVoxaModel
{
    /// <summary>The command's id (<c>cmd_...</c>), as <c>command.result</c> events name it.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>The object type: <c>call_action</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The call.</summary>
    [JsonPropertyName("call_id")]
    public string? CallId { get; init; }

    /// <summary><c>end</c>, <c>mute</c>, <c>unmute</c>, <c>say</c> or <c>transfer</c>.</summary>
    [JsonPropertyName("action")]
    public string? Action { get; init; }

    /// <summary><c>started</c> or <c>done</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Whether the agent is muted now.</summary>
    [JsonPropertyName("agent_muted")]
    public bool? AgentMuted { get; init; }

    /// <summary>Whether the caller is muted now (the agent does not hear them).</summary>
    [JsonPropertyName("caller_muted")]
    public bool? CallerMuted { get; init; }

    /// <summary>Whether the call is a simulated one (a sandbox key).</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }
}

/// <summary>
/// One event of a live call, from <c>Calls.StreamEventsAsync</c>. <see cref="Event"/> says what
/// happened (see <see cref="CallEventType"/>) and <see cref="Data"/> holds its fields. New kinds
/// of event can be added: skip one you do not know.
/// </summary>
public sealed record CallEvent : NexaVoxaModel
{
    /// <summary>
    /// The event's id, to resume after (<c>lastEventId</c>). Null for an event the API adds itself
    /// (the first <c>call.status</c> of a call not answered yet, and <c>call.ended</c>).
    /// </summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>The object type: <c>event</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>What happened, e.g. <c>transcript</c> or <c>call.ended</c> (see <see cref="CallEventType"/>).</summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }

    /// <summary>The call.</summary>
    [JsonPropertyName("call_id")]
    public string? CallId { get; init; }

    /// <summary>When it happened. A transcript's is when the turn began, so it can be earlier than the event before it.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>
    /// The event's fields, by <see cref="Event"/>: <c>call.status</c> has <c>status</c>;
    /// <c>transcript</c> has <c>segment_id</c>, <c>role</c>, <c>text</c>, <c>final</c> and
    /// <c>interrupted</c>; <c>agent.state</c> has <c>state</c>; <c>tool.started</c> has
    /// <c>tool_call_id</c> and <c>name</c>, and <c>tool.finished</c> adds <c>status</c>;
    /// <c>mute.changed</c> has <c>agent_muted</c> and <c>caller_muted</c>; <c>call.transfer</c>
    /// has <c>status</c>; <c>command.result</c> has <c>command_id</c>, <c>action</c>, <c>ok</c>
    /// and <c>error_code</c>; <c>call.ended</c> has <c>status</c> and
    /// <c>disconnect_reason</c>.
    /// </summary>
    [JsonPropertyName("data")]
    public IReadOnlyDictionary<string, JsonElement>? Data { get; init; }
}
