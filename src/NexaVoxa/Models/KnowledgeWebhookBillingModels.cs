using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexaVoxa.Core;

namespace NexaVoxa.Models;

/// <summary>Why a document failed.</summary>
public sealed record DocumentError : NexaVoxaModel
{
    /// <summary>A stable code.</summary>
    [JsonPropertyName("code")]
    public string? Code { get; init; }

    /// <summary>What went wrong, in plain words.</summary>
    [JsonPropertyName("message")]
    public string? Message { get; init; }
}

/// <summary>A document: text, a web page (its id is its URL) or an uploaded file.</summary>
public sealed record KnowledgeBaseDocument : NexaVoxaModel
{
    /// <summary>The document's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>kb_document</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The knowledge base it is in.</summary>
    [JsonPropertyName("knowledge_base_id")]
    public string? KnowledgeBaseId { get; init; }

    /// <summary><c>text</c>, <c>url</c> or <c>file</c>.</summary>
    [JsonPropertyName("source")]
    public string? Source { get; init; }

    /// <summary>The title.</summary>
    [JsonPropertyName("title")]
    public string? Title { get; init; }

    /// <summary>The web page it was read from.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>The uploaded file's name.</summary>
    [JsonPropertyName("filename")]
    public string? Filename { get; init; }

    /// <summary>
    /// <c>pending</c>, <c>indexing</c>, <c>ready</c> or <c>failed</c> (see <see cref="Error"/>
    /// and <see cref="DocumentStatus"/>).
    /// </summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>Why it failed.</summary>
    [JsonPropertyName("error")]
    public DocumentError? Error { get; init; }

    /// <summary>How many characters were indexed.</summary>
    [JsonPropertyName("chars")]
    public int? Chars { get; init; }

    /// <summary>Whether it was made with a sandbox key.</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }

    /// <summary>When it was added.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When it was last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>A knowledge base: your own text, web pages and files for agents to answer from.</summary>
public sealed record KnowledgeBase : NexaVoxaModel
{
    /// <summary>The knowledge base's id (made from its name).</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>knowledge_base</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The name.</summary>
    [JsonPropertyName("name")]
    public string? Name { get; init; }

    /// <summary>The web pages in it.</summary>
    [JsonPropertyName("urls")]
    public IReadOnlyList<string>? Urls { get; init; }

    /// <summary>How many documents it has.</summary>
    [JsonPropertyName("document_count")]
    public int? DocumentCount { get; init; }

    /// <summary><c>indexing</c> or <c>ready</c>.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>How many documents have each status.</summary>
    [JsonPropertyName("status_counts")]
    public IReadOnlyDictionary<string, int>? StatusCounts { get; init; }

    /// <summary>How many documents it has.</summary>
    [JsonPropertyName("documents")]
    public int? Documents { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>When it was last changed.</summary>
    [JsonPropertyName("updated_at")]
    public DateTimeOffset? UpdatedAt { get; init; }

    /// <summary>Sent by <c>KnowledgeBases.CreateAsync</c> only: the documents it made.</summary>
    [JsonPropertyName("documents_detail")]
    public IReadOnlyList<KnowledgeBaseDocument>? DocumentsDetail { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>A webhook endpoint: a signed POST to your URL when a call or campaign changes.</summary>
public sealed record WebhookEndpoint : NexaVoxaModel
{
    /// <summary>The endpoint's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>webhook_endpoint</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>Where deliveries are sent.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>Your description.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    /// <summary>The events it gets (<c>*</c> for all).</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<string>? Events { get; init; }

    /// <summary>Whether it gets deliveries.</summary>
    [JsonPropertyName("active")]
    public bool? Active { get; init; }

    /// <summary>Why the API switched it off.</summary>
    [JsonPropertyName("disabled_reason")]
    public string? DisabledReason { get; init; }

    /// <summary>Failed deliveries in a row.</summary>
    [JsonPropertyName("consecutive_failures")]
    public int? ConsecutiveFailures { get; init; }

    /// <summary>When the last delivery was sent.</summary>
    [JsonPropertyName("last_delivery_at")]
    public DateTimeOffset? LastDeliveryAt { get; init; }

    /// <summary>When the last delivery succeeded.</summary>
    [JsonPropertyName("last_success_at")]
    public DateTimeOffset? LastSuccessAt { get; init; }

    /// <summary>When it was created.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>
    /// The signing secret (<c>whsec_...</c>). Only <c>Webhooks.CreateAsync</c> and
    /// <c>Webhooks.RotateSecretAsync</c> return it, once: store it. <c>ToString()</c> shows it
    /// as <c>whsec_...</c>.
    /// </summary>
    [JsonPropertyName("secret")]
    public string? Secret { get; init; }

    /// <summary>Prints the fields, with <see cref="Secret"/> masked.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected override bool PrintMembers(StringBuilder builder)
    {
        builder.Append("Id = ").Append(Id)
            .Append(", Object = ").Append(Object)
            .Append(", Url = ").Append(Url)
            .Append(", Description = ").Append(Description)
            .Append(", Events = ").Append((object?)Events)
            .Append(", Active = ").Append((object?)Active)
            .Append(", DisabledReason = ").Append(DisabledReason)
            .Append(", ConsecutiveFailures = ").Append((object?)ConsecutiveFailures)
            .Append(", LastDeliveryAt = ").Append((object?)LastDeliveryAt)
            .Append(", LastSuccessAt = ").Append((object?)LastSuccessAt)
            .Append(", CreatedAt = ").Append((object?)CreatedAt)
            .Append(", Secret = ").Append(Masked.Secret(Secret));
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

/// <summary>Your webhook endpoints.</summary>
public sealed record WebhookEndpointList : ListObject<WebhookEndpoint>
{
    /// <summary>Every event name an endpoint can subscribe to.</summary>
    [JsonPropertyName("events")]
    public IReadOnlyList<string>? Events { get; init; }
}

/// <summary>An event you can subscribe to.</summary>
public sealed record WebhookEventType : NexaVoxaModel
{
    /// <summary>The event's name, e.g. <c>call.ended</c>.</summary>
    [JsonPropertyName("event")]
    [JsonRequired]
    public string Event { get; init; } = string.Empty;

    /// <summary>What it means.</summary>
    [JsonPropertyName("description")]
    public string? Description { get; init; }

    private protected override void CheckRequired()
    {
        if (Event is null)
        {
            Missing("event");
        }
    }
}

/// <summary>Every event you can subscribe to.</summary>
public sealed record WebhookEventTypeList : ListObject<WebhookEventType>
{
    /// <summary>Subscribe to this (<c>*</c>) for every event, including ones added later.</summary>
    [JsonPropertyName("wildcard")]
    public string? Wildcard { get; init; }
}

/// <summary>One delivery to a webhook endpoint, and what came back.</summary>
public sealed record WebhookDelivery : NexaVoxaModel
{
    /// <summary>The delivery's id.</summary>
    [JsonPropertyName("id")]
    [JsonRequired]
    public string Id { get; init; } = string.Empty;

    /// <summary>The object type: <c>webhook_delivery</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The endpoint.</summary>
    [JsonPropertyName("endpoint_id")]
    public string? EndpointId { get; init; }

    /// <summary>The event, e.g. <c>call.ended</c>.</summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }

    /// <summary>The call it is about.</summary>
    [JsonPropertyName("call_id")]
    public string? CallId { get; init; }

    /// <summary><c>pending</c>, <c>succeeded</c> or <c>failed</c> (see <see cref="WebhookDeliveryStatus"/>).</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>How many times it was sent.</summary>
    [JsonPropertyName("attempts")]
    public int? Attempts { get; init; }

    /// <summary>The HTTP status your endpoint answered with.</summary>
    [JsonPropertyName("response_status")]
    public int? ResponseStatus { get; init; }

    /// <summary>The start of what your endpoint answered.</summary>
    [JsonPropertyName("response_body")]
    public string? ResponseBody { get; init; }

    /// <summary>The last error.</summary>
    [JsonPropertyName("last_error")]
    public string? LastError { get; init; }

    /// <summary>When it is sent again.</summary>
    [JsonPropertyName("next_attempt_at")]
    public DateTimeOffset? NextAttemptAt { get; init; }

    /// <summary>When it was delivered.</summary>
    [JsonPropertyName("delivered_at")]
    public DateTimeOffset? DeliveredAt { get; init; }

    /// <summary>When it was made.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>What was sent.</summary>
    [JsonPropertyName("payload")]
    public IReadOnlyDictionary<string, JsonElement>? Payload { get; init; }

    private protected override void CheckRequired()
    {
        if (Id is null)
        {
            Missing("id");
        }
    }
}

/// <summary>A test delivery that was queued.</summary>
public sealed record WebhookTestResult : NexaVoxaModel
{
    /// <summary>The delivery's id.</summary>
    [JsonPropertyName("delivery_id")]
    public string? DeliveryId { get; init; }

    /// <summary>The delivery's status.</summary>
    [JsonPropertyName("status")]
    public string? Status { get; init; }

    /// <summary>The event sent.</summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }
}

/// <summary>A webhook delivery's body, as <see cref="NexaVoxaWebhook.Verify(byte[], string, string, TimeSpan?)"/> returns it.</summary>
public sealed record WebhookEvent : NexaVoxaModel
{
    /// <summary>The delivery's id: the same on every retry of it, so use it to skip one you handled.</summary>
    [JsonPropertyName("id")]
    public string? Id { get; init; }

    /// <summary>The object type: <c>event</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The event, e.g. <c>call.ended</c>. <c>Webhooks.ListEventTypesAsync</c> lists them all.</summary>
    [JsonPropertyName("event")]
    public string? Event { get; init; }

    /// <summary>The API version the body follows.</summary>
    [JsonPropertyName("api_version")]
    public string? ApiVersion { get; init; }

    /// <summary>When the event happened.</summary>
    [JsonPropertyName("created_at")]
    public DateTimeOffset? CreatedAt { get; init; }

    /// <summary>The object the event is about (for a call event, the call).</summary>
    [JsonPropertyName("data")]
    public IReadOnlyDictionary<string, JsonElement>? Data { get; init; }
}

/// <summary>Automatic top-ups.</summary>
public sealed record AutoReload : NexaVoxaModel
{
    /// <summary>Whether it is on.</summary>
    [JsonPropertyName("enabled")]
    public bool? Enabled { get; init; }

    /// <summary>The balance, in cents, under which it tops up.</summary>
    [JsonPropertyName("threshold_cents")]
    public long? ThresholdCents { get; init; }

    /// <summary>How much it adds, in cents.</summary>
    [JsonPropertyName("amount_cents")]
    public long? AmountCents { get; init; }
}

/// <summary>Your balance.</summary>
public sealed record Balance : NexaVoxaModel
{
    /// <summary>The object type: <c>balance</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The balance, in cents.</summary>
    [JsonPropertyName("balance_cents")]
    public decimal? BalanceCents { get; init; }

    /// <summary>The currency, e.g. <c>usd</c>.</summary>
    [JsonPropertyName("currency")]
    public string? Currency { get; init; }

    /// <summary>Free credit you can still claim, in cents.</summary>
    [JsonPropertyName("free_credit_claimable_cents")]
    public decimal? FreeCreditClaimableCents { get; init; }

    /// <summary>Automatic top-ups.</summary>
    [JsonPropertyName("auto_reload")]
    public AutoReload? AutoReload { get; init; }

    /// <summary>Whether the account is never charged.</summary>
    [JsonPropertyName("exempt")]
    public bool? Exempt { get; init; }
}

/// <summary>One line of usage.</summary>
public sealed record UsageItem : NexaVoxaModel
{
    /// <summary>Grouped by <c>day</c>: the UTC day, <c>YYYY-MM-DD</c>.</summary>
    [JsonPropertyName("date")]
    public string? Date { get; init; }

    /// <summary>Grouped by <c>agent</c>: the agent (null for charges no agent made).</summary>
    [JsonPropertyName("agent_id")]
    public long? AgentId { get; init; }

    /// <summary>Grouped by <c>agent</c>: the agent's name.</summary>
    [JsonPropertyName("agent_name")]
    public string? AgentName { get; init; }

    /// <summary>What was charged for.</summary>
    [JsonPropertyName("component")]
    public string? Component { get; init; }

    /// <summary>How many calls.</summary>
    [JsonPropertyName("calls")]
    public int? Calls { get; init; }

    /// <summary>How many minutes.</summary>
    [JsonPropertyName("minutes")]
    public double? Minutes { get; init; }

    /// <summary>The charge, in cents.</summary>
    [JsonPropertyName("cents")]
    public decimal? Cents { get; init; }
}

/// <summary>What you were charged between two UTC days.</summary>
public sealed record Usage : NexaVoxaModel
{
    /// <summary>The object type: <c>usage</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The first UTC day, <c>YYYY-MM-DD</c> (the API's <c>from</c>).</summary>
    [JsonPropertyName("from")]
    public string? From { get; init; }

    /// <summary>The last UTC day, <c>YYYY-MM-DD</c>.</summary>
    [JsonPropertyName("to")]
    public string? To { get; init; }

    /// <summary><c>day</c> or <c>agent</c>.</summary>
    [JsonPropertyName("group_by")]
    public string? GroupBy { get; init; }

    /// <summary>The currency, e.g. <c>usd</c>.</summary>
    [JsonPropertyName("currency")]
    public string? Currency { get; init; }

    /// <summary>The total, in cents.</summary>
    [JsonPropertyName("total_cents")]
    public decimal? TotalCents { get; init; }

    /// <summary>The lines.</summary>
    [JsonPropertyName("items")]
    public IReadOnlyList<UsageItem>? Items { get; init; }
}

/// <summary>A card payment page that adds credit. A sandbox key gets a placeholder.</summary>
public sealed record TopUpLink : NexaVoxaModel
{
    /// <summary>The object type: <c>top_up_link</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The page to open.</summary>
    [JsonPropertyName("url")]
    public string? Url { get; init; }

    /// <summary>The order's reference.</summary>
    [JsonPropertyName("order_ref")]
    public string? OrderRef { get; init; }

    /// <summary>How much it adds, in cents.</summary>
    [JsonPropertyName("amount_cents")]
    public long? AmountCents { get; init; }

    /// <summary>The currency, e.g. <c>usd</c>.</summary>
    [JsonPropertyName("currency")]
    public string? Currency { get; init; }

    /// <summary>When the link stops working.</summary>
    [JsonPropertyName("expires_at")]
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Whether it is a sandbox placeholder.</summary>
    [JsonPropertyName("sandbox")]
    public bool? Sandbox { get; init; }
}
