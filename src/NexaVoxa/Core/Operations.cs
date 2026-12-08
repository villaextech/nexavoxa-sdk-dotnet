using System;
using System.Collections.Generic;

namespace NexaVoxa.Core;

/// <summary>One API operation, and the method that calls it.</summary>
internal sealed class Operation
{
    public Operation(
        string name,
        string member,
        string method,
        string path,
        bool idempotent = false,
        bool paged = false,
        string cursor = "id",
        bool auth = true)
    {
        Name = name;
        Member = member;
        Method = method;
        Path = path;
        Idempotent = idempotent;
        Paged = paged;
        Cursor = cursor;
        Auth = auth;
    }

    /// <summary>The name every NexaVoxa library shares: <c>agents.web_keys.create</c>.</summary>
    public string Name { get; }

    /// <summary>The method that calls it, from the client: <c>Agents.WebKeys.CreateAsync</c>.</summary>
    public string Member { get; }

    /// <summary>The HTTP method.</summary>
    public string Method { get; }

    /// <summary>The path template, as in the OpenAPI document.</summary>
    public string Path { get; }

    /// <summary>The API accepts an <c>Idempotency-Key</c> here; one is sent on every attempt.</summary>
    public bool Idempotent { get; }

    /// <summary>A paged list (<c>limit</c>/<c>starting_after</c>, <c>has_more</c>).</summary>
    public bool Paged { get; }

    /// <summary>The field of the last item on a page that the next page starts after.</summary>
    public string Cursor { get; }

    /// <summary>Sends the API key. False only for the browser-call route (publishable key).</summary>
    public bool Auth { get; }

    /// <summary>Which retry rules apply.</summary>
    public RequestKind Kind => Method is "GET" or "DELETE"
        ? RequestKind.Read
        : Auth ? RequestKind.Write : RequestKind.UnauthenticatedWrite;
}

/// <summary>
/// Every API operation this library calls, and the method that calls it. The resource methods
/// look their HTTP method, path and idempotency rule up here by name, so this table is what the
/// library actually does. The contract test checks it against the published OpenAPI document both
/// ways: every operation in the document has exactly one entry, and every entry is in the
/// document. An endpoint added to the API without a method here fails that test.
/// </summary>
internal static class Operations
{
    private static readonly Operation[] All =
    {
        // Agents
        new("agents.create", "Agents.CreateAsync", "POST", "/v1/agents", idempotent: true),
        new("agents.list", "Agents.ListAsync", "GET", "/v1/agents", paged: true),
        new("agents.templates", "Agents.ListTemplatesAsync", "GET", "/v1/agents/templates"),
        new("agents.options", "Agents.GetOptionsAsync", "GET", "/v1/agents/options"),
        new("agents.get", "Agents.GetAsync", "GET", "/v1/agents/{agent_id}"),
        new("agents.update", "Agents.UpdateAsync", "PATCH", "/v1/agents/{agent_id}", idempotent: true),
        new("agents.delete", "Agents.DeleteAsync", "DELETE", "/v1/agents/{agent_id}"),
        new("agents.web_keys.create", "Agents.WebKeys.CreateAsync", "POST", "/v1/agents/{agent_id}/web-keys", idempotent: true),
        new("agents.web_keys.list", "Agents.WebKeys.ListAsync", "GET", "/v1/agents/{agent_id}/web-keys"),
        new("agents.web_keys.update", "Agents.WebKeys.UpdateAsync", "PATCH", "/v1/agents/{agent_id}/web-keys/{key_id}", idempotent: true),
        new("agents.web_keys.delete", "Agents.WebKeys.DeleteAsync", "DELETE", "/v1/agents/{agent_id}/web-keys/{key_id}"),

        // Calls
        new("calls.create", "Calls.CreateAsync", "POST", "/v1/calls", idempotent: true),
        new("calls.list", "Calls.ListAsync", "GET", "/v1/calls", paged: true),
        new("calls.get", "Calls.GetAsync", "GET", "/v1/calls/{call_id}"),
        new("calls.erase", "Calls.EraseAsync", "DELETE", "/v1/calls/{call_id}"),
        new("calls.recording", "Calls.GetRecordingAsync", "GET", "/v1/calls/{call_id}/recording"),
        new("calls.set_outcome", "Calls.SetOutcomeAsync", "PATCH", "/v1/calls/{call_id}/outcome", idempotent: true),
        new("calls.create_web", "Calls.CreateWebAsync", "POST", "/v1/calls/web", idempotent: true),
        new("calls.create_browser", "Calls.CreateBrowserAsync", "POST", "/v1/calls/web/browser", auth: false),

        // Campaigns
        new("campaigns.create", "Campaigns.CreateAsync", "POST", "/v1/campaigns", idempotent: true),
        new("campaigns.list", "Campaigns.ListAsync", "GET", "/v1/campaigns", paged: true),
        new("campaigns.get", "Campaigns.GetAsync", "GET", "/v1/campaigns/{campaign_id}"),
        new("campaigns.delete", "Campaigns.DeleteAsync", "DELETE", "/v1/campaigns/{campaign_id}"),
        new("campaigns.start", "Campaigns.StartAsync", "POST", "/v1/campaigns/{campaign_id}/start", idempotent: true),
        new("campaigns.pause", "Campaigns.PauseAsync", "POST", "/v1/campaigns/{campaign_id}/pause", idempotent: true),
        new("campaigns.resume", "Campaigns.ResumeAsync", "POST", "/v1/campaigns/{campaign_id}/resume", idempotent: true),
        new("campaigns.cancel", "Campaigns.CancelAsync", "POST", "/v1/campaigns/{campaign_id}/cancel", idempotent: true),
        new("campaigns.results", "Campaigns.ListResultsAsync", "GET", "/v1/campaigns/{campaign_id}/results", paged: true, cursor: "to"),

        // Phone numbers
        new("phone_numbers.list", "PhoneNumbers.ListAsync", "GET", "/v1/phone-numbers"),
        new("phone_numbers.register", "PhoneNumbers.RegisterAsync", "POST", "/v1/phone-numbers", idempotent: true),
        new("phone_numbers.search_available", "PhoneNumbers.SearchAvailableAsync", "GET", "/v1/phone-numbers/available"),
        new("phone_numbers.purchase", "PhoneNumbers.PurchaseAsync", "POST", "/v1/phone-numbers/purchase", idempotent: true),
        new("phone_numbers.assign", "PhoneNumbers.AssignAsync", "POST", "/v1/phone-numbers/{number_id}/assign", idempotent: true),
        new("phone_numbers.reply_status", "PhoneNumbers.GetReplyStatusAsync", "GET", "/v1/phone-numbers/replies"),
        new("phone_numbers.enable_replies", "PhoneNumbers.EnableRepliesAsync", "POST", "/v1/phone-numbers/{number_id}/enable-replies", idempotent: true),

        // Knowledge bases
        new("knowledge_bases.create", "KnowledgeBases.CreateAsync", "POST", "/v1/knowledge-bases", idempotent: true),
        new("knowledge_bases.list", "KnowledgeBases.ListAsync", "GET", "/v1/knowledge-bases", paged: true),
        new("knowledge_bases.get", "KnowledgeBases.GetAsync", "GET", "/v1/knowledge-bases/{kb_id}"),
        new("knowledge_bases.delete", "KnowledgeBases.DeleteAsync", "DELETE", "/v1/knowledge-bases/{kb_id}"),
        new("knowledge_bases.documents.list", "KnowledgeBases.Documents.ListAsync", "GET", "/v1/knowledge-bases/{kb_id}/documents", paged: true),
        new("knowledge_bases.documents.add", "KnowledgeBases.Documents.AddAsync", "POST", "/v1/knowledge-bases/{kb_id}/documents", idempotent: true),
        new("knowledge_bases.documents.upload", "KnowledgeBases.Documents.UploadAsync", "POST", "/v1/knowledge-bases/{kb_id}/documents/upload", idempotent: true),
        new("knowledge_bases.documents.get", "KnowledgeBases.Documents.GetAsync", "GET", "/v1/knowledge-bases/{kb_id}/documents/{doc_id}"),
        new("knowledge_bases.documents.delete", "KnowledgeBases.Documents.DeleteAsync", "DELETE", "/v1/knowledge-bases/{kb_id}/documents/{doc_id}"),

        // Webhooks
        new("webhooks.create", "Webhooks.CreateAsync", "POST", "/v1/webhook-endpoints", idempotent: true),
        new("webhooks.list", "Webhooks.ListAsync", "GET", "/v1/webhook-endpoints"),
        new("webhooks.list_event_types", "Webhooks.ListEventTypesAsync", "GET", "/v1/webhook-endpoints/events"),
        new("webhooks.update", "Webhooks.UpdateAsync", "PATCH", "/v1/webhook-endpoints/{endpoint_id}", idempotent: true),
        new("webhooks.delete", "Webhooks.DeleteAsync", "DELETE", "/v1/webhook-endpoints/{endpoint_id}"),
        new("webhooks.list_deliveries", "Webhooks.ListDeliveriesAsync", "GET", "/v1/webhook-endpoints/{endpoint_id}/deliveries", paged: true),
        new("webhooks.retry_delivery", "Webhooks.RetryDeliveryAsync", "POST", "/v1/webhook-endpoints/{endpoint_id}/deliveries/{delivery_id}/retry", idempotent: true),
        new("webhooks.rotate_secret", "Webhooks.RotateSecretAsync", "POST", "/v1/webhook-endpoints/{endpoint_id}/rotate-secret", idempotent: true),
        new("webhooks.test", "Webhooks.TestAsync", "POST", "/v1/webhook-endpoints/{endpoint_id}/test", idempotent: true),

        // Billing
        new("billing.balance", "Billing.GetBalanceAsync", "GET", "/v1/billing/balance"),
        new("billing.usage", "Billing.GetUsageAsync", "GET", "/v1/billing/usage"),
        new("billing.create_top_up_link", "Billing.CreateTopUpLinkAsync", "POST", "/v1/billing/top-up-links", idempotent: true),
    };

    private static readonly Dictionary<string, Operation> ByName = Index();

    /// <summary>Every operation, in the order above.</summary>
    public static IReadOnlyList<Operation> List => All;

    /// <summary>Operations in the API's document that this library deliberately does not wrap.</summary>
    public static IReadOnlyDictionary<string, string> Excluded { get; } = new Dictionary<string, string>
    {
        ["POST /v1/mcp"] = "The MCP endpoint is JSON-RPC 2.0 for AI assistants; point an MCP client at it.",
    };

    /// <summary>The operation with this name.</summary>
    public static Operation Get(string name) => ByName[name];

    private static Dictionary<string, Operation> Index()
    {
        var index = new Dictionary<string, Operation>(StringComparer.Ordinal);
        foreach (var operation in All)
        {
            index.Add(operation.Name, operation);
        }

        return index;
    }
}
