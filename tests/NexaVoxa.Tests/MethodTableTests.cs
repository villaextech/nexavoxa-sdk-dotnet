using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>Every method, once: the request it sends and the object it returns.</summary>
public class MethodTableTests
{
    private const string Page = "{\"object\":\"list\",\"data\":[],\"has_more\":false}";
    private const string List = "{\"object\":\"list\",\"data\":[]}";

    private sealed class Case
    {
        public Case(string operation, string pathAndQuery, string answer, Func<NexaVoxaClient, Task<object>> call, string? body = null)
        {
            Operation = operation;
            PathAndQuery = pathAndQuery;
            Answer = answer;
            Call = call;
            Body = body;
        }

        public string Operation { get; }

        public string PathAndQuery { get; }

        public string Answer { get; }

        public Func<NexaVoxaClient, Task<object>> Call { get; }

        /// <summary>The JSON body expected; null for none.</summary>
        public string? Body { get; }
    }

    private const string Ended =
        "id: 7-0\nevent: call.ended\ndata: {\"id\":\"7-0\",\"object\":\"event\",\"event\":\"call.ended\",\"call_id\":\"call_1\",\"data\":{\"status\":\"completed\"}}\n\n";

    private static async Task<object> Box<T>(Task<T> task) => (await task)!;

    private static async Task<object> First<T>(IAsyncEnumerable<T> items)
    {
        await foreach (var item in items)
        {
            return item!;
        }

        throw new InvalidOperationException("The stream ended with no item.");
    }

    private static readonly Case[] Cases =
    {
        // Agents
        new("agents.create", "/v1/agents", "{\"id\":1}", c => Box(c.Agents.CreateAsync(new AgentCreateParams { TemplateId = 3, Name = "A" })), "{\"template_id\":3,\"name\":\"A\"}"),
        new("agents.list", "/v1/agents?limit=10", Page, c => Box(c.Agents.ListAsync(new AgentListParams { Limit = 10 }))),
        new("agents.templates", "/v1/agents/templates", List, c => Box(c.Agents.ListTemplatesAsync())),
        new("agents.options", "/v1/agents/options", "{\"object\":\"agent_options\"}", c => Box(c.Agents.GetOptionsAsync())),
        new("agents.get", "/v1/agents/1", "{\"id\":1}", c => Box(c.Agents.GetAsync(1))),
        new("agents.update", "/v1/agents/1", "{\"id\":1}", c => Box(c.Agents.UpdateAsync(1, new AgentUpdateParams { MaxDurationSecs = 300 })), "{\"max_duration_secs\":300}"),
        new("agents.delete", "/v1/agents/1", string.Empty, c => Box(c.Agents.DeleteAsync(1))),
        new("agents.web_keys.create", "/v1/agents/1/web-keys", "{\"id\":2}", c => Box(c.Agents.WebKeys.CreateAsync(1, new WebCallKeyCreateParams { AllowedOrigins = new[] { "https://a.example" } })), "{\"allowed_origins\":[\"https://a.example\"]}"),
        new("agents.web_keys.list", "/v1/agents/1/web-keys", List, c => Box(c.Agents.WebKeys.ListAsync(1))),
        new("agents.web_keys.update", "/v1/agents/1/web-keys/2", "{\"id\":2}", c => Box(c.Agents.WebKeys.UpdateAsync(1, 2, new WebCallKeyUpdateParams { Enabled = false })), "{\"enabled\":false}"),
        new("agents.web_keys.delete", "/v1/agents/1/web-keys/2", string.Empty, c => Box(c.Agents.WebKeys.DeleteAsync(1, 2))),

        // Calls
        new("calls.create", "/v1/calls", "{\"id\":\"call_1\"}", c => Box(c.Calls.CreateAsync(new CallCreateParams { AgentId = 1, To = "+14155550100" })), "{\"agent_id\":1,\"to\":\"+14155550100\"}"),
        new("calls.list", "/v1/calls?outcome=booked", Page, c => Box(c.Calls.ListAsync(new CallListParams { Outcome = CallOutcomes.Booked }))),
        new("calls.get", "/v1/calls/call_1", "{\"id\":\"call_1\"}", c => Box(c.Calls.GetAsync("call_1"))),
        new("calls.erase", "/v1/calls/call_1", "{\"id\":\"call_1\",\"erased\":true}", c => Box(c.Calls.EraseAsync("call_1"))),
        new("calls.recording", "/v1/calls/call_1/recording", "{\"url\":\"https://r.example\"}", c => Box(c.Calls.GetRecordingAsync("call_1"))),
        new("calls.set_outcome", "/v1/calls/call_1/outcome", "{\"id\":\"call_1\"}", c => Box(c.Calls.SetOutcomeAsync("call_1", new CallOutcomeSetParams { Outcome = CallOutcomes.FollowUp, Detail = "Later" })), "{\"outcome\":\"follow_up\",\"detail\":\"Later\"}"),
        new("calls.create_web", "/v1/calls/web", "{\"id\":\"call_2\"}", c => Box(c.Calls.CreateWebAsync(new WebCallCreateParams { AgentId = 1 })), "{\"agent_id\":1}"),
        new("calls.create_browser", "/v1/calls/web/browser", "{\"id\":\"call_3\"}", c => Box(c.Calls.CreateBrowserAsync(new BrowserCallCreateParams { PublicKey = "pk_1", TurnstileToken = null })), "{\"public_key\":\"pk_1\",\"turnstile_token\":null}"),

        // Live calls
        new("calls.events", "/v1/calls/call_1/events", Ended, c => First(c.Calls.StreamEventsAsync("call_1"))),
        new("calls.end", "/v1/calls/call_1/end", "{\"id\":\"cmd_1\",\"object\":\"call_action\"}", c => Box(c.Calls.EndAsync("call_1"))),
        new("calls.mute", "/v1/calls/call_1/mute", "{\"id\":\"cmd_2\"}", c => Box(c.Calls.MuteAsync("call_1", new CallMuteParams { Target = MuteTarget.Caller })), "{\"target\":\"caller\"}"),
        new("calls.unmute", "/v1/calls/call_1/unmute", "{\"id\":\"cmd_3\"}", c => Box(c.Calls.UnmuteAsync("call_1")), "{}"),
        new("calls.say", "/v1/calls/call_1/say", "{\"id\":\"cmd_4\"}", c => Box(c.Calls.SayAsync("call_1", new CallSayParams { Text = "Hi", EndAfter = true })), "{\"text\":\"Hi\",\"end_after\":true}"),
        new("calls.transfer", "/v1/calls/call_1/transfer", "{\"id\":\"cmd_5\"}", c => Box(c.Calls.TransferAsync("call_1", new CallTransferParams { To = "+14155550199", Message = null })), "{\"to\":\"+14155550199\",\"message\":null}"),

        // Campaigns
        new("campaigns.create", "/v1/campaigns", "{\"id\":5}", c => Box(c.Campaigns.CreateAsync(new CampaignCreateParams { Name = "C", AgentId = 1, Contacts = new[] { new CampaignContactParams { To = "+1" } } })), "{\"name\":\"C\",\"agent_id\":1,\"contacts\":[{\"to\":\"+1\"}]}"),
        new("campaigns.list", "/v1/campaigns?starting_after=9", Page, c => Box(c.Campaigns.ListAsync(new CampaignListParams { StartingAfter = 9 }))),
        new("campaigns.get", "/v1/campaigns/5", "{\"id\":5}", c => Box(c.Campaigns.GetAsync(5))),
        new("campaigns.delete", "/v1/campaigns/5", string.Empty, c => Box(c.Campaigns.DeleteAsync(5))),
        new("campaigns.start", "/v1/campaigns/5/start", "{\"id\":5}", c => Box(c.Campaigns.StartAsync(5))),
        new("campaigns.pause", "/v1/campaigns/5/pause", "{\"id\":5}", c => Box(c.Campaigns.PauseAsync(5))),
        new("campaigns.resume", "/v1/campaigns/5/resume", "{\"id\":5}", c => Box(c.Campaigns.ResumeAsync(5))),
        new("campaigns.cancel", "/v1/campaigns/5/cancel", "{\"id\":5}", c => Box(c.Campaigns.CancelAsync(5))),
        new("campaigns.results", "/v1/campaigns/5/results?limit=1", Page, c => Box(c.Campaigns.ListResultsAsync(5, new CampaignResultListParams { Limit = 1 }))),

        // Phone numbers
        new("phone_numbers.list", "/v1/phone-numbers", List, c => Box(c.PhoneNumbers.ListAsync())),
        new("phone_numbers.register", "/v1/phone-numbers", "{\"id\":\"pn_1\"}", c => Box(c.PhoneNumbers.RegisterAsync(new PhoneNumberRegisterParams { PhoneNumber = "+1", AgentId = null })), "{\"phone_number\":\"+1\",\"agent_id\":null}"),
        new("phone_numbers.search_available", "/v1/phone-numbers/available?country=US&area_code=415&limit=3", List, c => Box(c.PhoneNumbers.SearchAvailableAsync(new AvailableNumberSearchParams { Country = "US", AreaCode = "415", Limit = 3 }))),
        new("phone_numbers.purchase", "/v1/phone-numbers/purchase", "{\"phone_number\":\"+1\"}", c => Box(c.PhoneNumbers.PurchaseAsync(new PhoneNumberPurchaseParams { PhoneNumber = "+1", Label = "Main" })), "{\"phone_number\":\"+1\",\"label\":\"Main\"}"),
        new("phone_numbers.assign", "/v1/phone-numbers/pn_1/assign", "{\"id\":\"pn_1\"}", c => Box(c.PhoneNumbers.AssignAsync("pn_1", new PhoneNumberAssignParams { AgentId = 4 })), "{\"agent_id\":4}"),
        new("phone_numbers.reply_status", "/v1/phone-numbers/replies?numbers=%2B1", "{\"available\":true}", c => Box(c.PhoneNumbers.GetReplyStatusAsync(new[] { "+1" }))),
        new("phone_numbers.enable_replies", "/v1/phone-numbers/pn_1/enable-replies", "{\"changed\":true}", c => Box(c.PhoneNumbers.EnableRepliesAsync("pn_1"))),
        new("phone_numbers.get", "/v1/phone-numbers/%2B14155550100", "{\"id\":\"pn_1\"}", c => Box(c.PhoneNumbers.GetAsync("+14155550100"))),
        new("phone_numbers.update", "/v1/phone-numbers/pn_1", "{\"id\":\"pn_1\"}", c => Box(c.PhoneNumbers.UpdateAsync("pn_1", new PhoneNumberUpdateParams { InboundConfigUrl = "https://h.example/inbound" })), "{\"inbound_config_url\":\"https://h.example/inbound\"}"),
        new("phone_numbers.delete", "/v1/phone-numbers/pn_1", string.Empty, c => Box(c.PhoneNumbers.DeleteAsync("pn_1"))),
        new("phone_numbers.unassign", "/v1/phone-numbers/pn_1/unassign", "{\"id\":\"pn_1\"}", c => Box(c.PhoneNumbers.UnassignAsync("pn_1"))),
        new("phone_numbers.rotate_inbound_config_secret", "/v1/phone-numbers/pn_1/inbound-config/rotate-secret", "{\"id\":\"pn_1\",\"inbound_config_secret\":\"s_1\"}", c => Box(c.PhoneNumbers.RotateInboundConfigSecretAsync("pn_1"))),
        new("phone_numbers.test_inbound_config", "/v1/phone-numbers/pn_1/inbound-config/test", "{\"object\":\"inbound_config_test\",\"ok\":true}", c => Box(c.PhoneNumbers.TestInboundConfigAsync("pn_1", new InboundConfigTestParams { From = null })), "{\"from\":null}"),

        // SIP trunks
        new("sip_trunks.list", "/v1/sip-trunks", List, c => Box(c.SipTrunks.ListAsync())),
        new("sip_trunks.create", "/v1/sip-trunks", "{\"id\":\"ST_1\"}", c => Box(c.SipTrunks.CreateAsync(new SipTrunkCreateParams { Name = "Main", Address = "sip.example.com", PhoneNumber = "+14155550100" })), "{\"name\":\"Main\",\"address\":\"sip.example.com\",\"phone_number\":\"+14155550100\"}"),
        new("sip_trunks.get", "/v1/sip-trunks/ST_1", "{\"id\":\"ST_1\"}", c => Box(c.SipTrunks.GetAsync("ST_1"))),
        new("sip_trunks.delete", "/v1/sip-trunks/ST_1", string.Empty, c => Box(c.SipTrunks.DeleteAsync("ST_1"))),

        // Messages
        new("messages.list", "/v1/messages?direction=inbound&created_after=2026-12-01T09%3A00%3A00%2B00%3A00", Page, c => Box(c.Messages.ListAsync(new MessageListParams { Direction = MessageDirection.Inbound, CreatedAfter = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero) }))),
        new("messages.send", "/v1/messages", "{\"id\":7}", c => Box(c.Messages.SendAsync(new MessageSendParams { To = "+14155550123", Body = "Hi" })), "{\"to\":\"+14155550123\",\"body\":\"Hi\"}"),
        new("messages.opt_out_status", "/v1/messages/opt-out-status?number=%2B14155550123", "{\"object\":\"opt_out_status\",\"opted_out\":false}", c => Box(c.Messages.GetOptOutStatusAsync("+14155550123"))),
        new("messages.get", "/v1/messages/7", "{\"id\":7}", c => Box(c.Messages.GetAsync(7))),

        // Contacts
        new("contacts.list", "/v1/contacts?search=mar&include_visitors=true", Page, c => Box(c.Contacts.ListAsync(new ContactListParams { Search = "mar", IncludeVisitors = true }))),
        new("contacts.create", "/v1/contacts", "{\"id\":3,\"created\":true}", c => Box(c.Contacts.CreateAsync(new ContactCreateParams { Phone = "+14155550123", Tags = new[] { "vip" } })), "{\"phone\":\"+14155550123\",\"tags\":[\"vip\"]}"),
        new("contacts.get", "/v1/contacts/3", "{\"id\":3}", c => Box(c.Contacts.GetAsync(3))),
        new("contacts.update", "/v1/contacts/3", "{\"id\":3}", c => Box(c.Contacts.UpdateAsync(3, new ContactUpdateParams { Status = ContactStatus.Customer })), "{\"status\":\"customer\"}"),
        new("contacts.delete", "/v1/contacts/3", string.Empty, c => Box(c.Contacts.DeleteAsync(3))),

        // Conversations
        new("conversations.list", "/v1/conversations?limit=5&starting_after=c_9", Page, c => Box(c.Conversations.ListAsync(new ConversationListParams { Limit = 5, StartingAfter = "c_9" }))),
        new("conversations.get", "/v1/conversations/3?limit=5&starting_after=i_9", "{\"id\":3,\"items\":" + Page + "}", c => Box(c.Conversations.GetAsync(3, new ConversationItemListParams { Limit = 5, StartingAfter = "i_9" }))),
        new("conversations.mark_read", "/v1/conversations/3/read", "{\"id\":3,\"object\":\"conversation\",\"unread_count\":0}", c => Box(c.Conversations.MarkReadAsync(3)), "{}"),
        new("conversations.reply", "/v1/conversations/3/reply", "{\"id\":8}", c => Box(c.Conversations.ReplyAsync(3, new ConversationReplyParams { Body = "See you", Channel = MessageChannel.Sms })), "{\"body\":\"See you\",\"channel\":\"sms\"}"),

        // Knowledge bases
        new("knowledge_bases.create", "/v1/knowledge-bases", "{\"id\":\"kb_1\"}", c => Box(c.KnowledgeBases.CreateAsync(new KnowledgeBaseCreateParams { Name = "K", Urls = new[] { "https://k.example" } })), "{\"name\":\"K\",\"urls\":[\"https://k.example\"]}"),
        new("knowledge_bases.list", "/v1/knowledge-bases", Page, c => Box(c.KnowledgeBases.ListAsync())),
        new("knowledge_bases.get", "/v1/knowledge-bases/kb_1", "{\"id\":\"kb_1\"}", c => Box(c.KnowledgeBases.GetAsync("kb_1"))),
        new("knowledge_bases.delete", "/v1/knowledge-bases/kb_1", string.Empty, c => Box(c.KnowledgeBases.DeleteAsync("kb_1"))),
        new("knowledge_bases.documents.list", "/v1/knowledge-bases/kb_1/documents?starting_after=doc_0", Page, c => Box(c.KnowledgeBases.Documents.ListAsync("kb_1", new DocumentListParams { StartingAfter = "doc_0" }))),
        new("knowledge_bases.documents.add", "/v1/knowledge-bases/kb_1/documents", "{\"id\":\"doc_1\"}", c => Box(c.KnowledgeBases.Documents.AddAsync("kb_1", new DocumentAddParams { Text = "T", DocId = "d" })), "{\"text\":\"T\",\"doc_id\":\"d\"}"),
        new("knowledge_bases.documents.upload", "/v1/knowledge-bases/kb_1/documents/upload", "{\"id\":\"doc_2\"}", c => Box(c.KnowledgeBases.Documents.UploadAsync("kb_1", FileUpload.FromBytes(new byte[] { 1 }, "a.txt")))),
        new("knowledge_bases.documents.get", "/v1/knowledge-bases/kb_1/documents/doc_1", "{\"id\":\"doc_1\"}", c => Box(c.KnowledgeBases.Documents.GetAsync("kb_1", "doc_1"))),
        new("knowledge_bases.documents.delete", "/v1/knowledge-bases/kb_1/documents/doc_1", string.Empty, c => Box(c.KnowledgeBases.Documents.DeleteAsync("kb_1", "doc_1"))),

        // Webhooks
        new("webhooks.create", "/v1/webhook-endpoints", "{\"id\":\"whep_1\",\"secret\":\"whsec_1\"}", c => Box(c.Webhooks.CreateAsync(new WebhookEndpointCreateParams { Url = "https://h.example", Events = new[] { "*" } })), "{\"url\":\"https://h.example\",\"events\":[\"*\"]}"),
        new("webhooks.list", "/v1/webhook-endpoints", List, c => Box(c.Webhooks.ListAsync())),
        new("webhooks.list_event_types", "/v1/webhook-endpoints/events", List, c => Box(c.Webhooks.ListEventTypesAsync())),
        new("webhooks.update", "/v1/webhook-endpoints/whep_1", "{\"id\":\"whep_1\"}", c => Box(c.Webhooks.UpdateAsync("whep_1", new WebhookEndpointUpdateParams { Description = null })), "{\"description\":null}"),
        new("webhooks.delete", "/v1/webhook-endpoints/whep_1", string.Empty, c => Box(c.Webhooks.DeleteAsync("whep_1"))),
        new("webhooks.list_deliveries", "/v1/webhook-endpoints/whep_1/deliveries", Page, c => Box(c.Webhooks.ListDeliveriesAsync("whep_1"))),
        new("webhooks.retry_delivery", "/v1/webhook-endpoints/whep_1/deliveries/whd_1/retry", "{\"id\":\"whd_1\"}", c => Box(c.Webhooks.RetryDeliveryAsync("whep_1", "whd_1"))),
        new("webhooks.rotate_secret", "/v1/webhook-endpoints/whep_1/rotate-secret", "{\"id\":\"whep_1\"}", c => Box(c.Webhooks.RotateSecretAsync("whep_1"))),
        new("webhooks.test", "/v1/webhook-endpoints/whep_1/test", "{\"status\":\"pending\"}", c => Box(c.Webhooks.TestAsync("whep_1"))),

        // Billing
        new("billing.balance", "/v1/billing/balance", "{\"object\":\"balance\",\"balance_cents\":1250.5}", c => Box(c.Billing.GetBalanceAsync())),
        new("billing.usage", "/v1/billing/usage?group_by=agent", "{\"object\":\"usage\"}", c => Box(c.Billing.GetUsageAsync(new UsageParams { GroupBy = UsageGroupBy.Agent }))),
        new("billing.create_top_up_link", "/v1/billing/top-up-links", "{\"url\":\"https://pay.example\"}", c => Box(c.Billing.CreateTopUpLinkAsync(new TopUpLinkCreateParams { AmountCents = 500 })), "{\"amount_cents\":500}"),
    };

    public static TheoryData<string> CaseNames()
    {
        var data = new TheoryData<string>();
        foreach (var item in Cases)
        {
            data.Add(item.Operation);
        }

        return data;
    }

    [Fact]
    public void The_table_covers_every_operation_once()
    {
        Assert.Equal(
            Operations.List.Select(op => op.Name).OrderBy(x => x, StringComparer.Ordinal),
            Cases.Select(c => c.Operation).OrderBy(x => x, StringComparer.Ordinal));
    }

    [Theory]
    [MemberData(nameof(CaseNames))]
    public async Task Each_method_sends_its_operation(string name)
    {
        var item = Cases.Single(c => c.Operation == name);
        var operation = Operations.Get(name);
        using var t = new TestClient();
        if (item.Answer.Length == 0)
        {
            t.Handler.Empty(204);
        }
        else if (name == "calls.events")
        {
            t.Handler.Text(200, item.Answer, "text/event-stream", ("X-Request-Id", "req_table"));
        }
        else
        {
            t.Handler.Json(200, item.Answer, ("X-Request-Id", "req_table"));
        }

        var result = await item.Call(t.Client);
        var request = t.Single;
        Assert.Equal(operation.Method, request.Method);
        Assert.Equal(item.PathAndQuery, request.PathAndQuery);
        Assert.Equal(operation.Idempotent, request.Header("Idempotency-Key") is not null);
        Assert.Equal(operation.Auth, request.Header("Authorization") is not null);
        Assert.Equal("nexavoxa-dotnet/" + NexaVoxaClient.LibraryVersion, request.Header("User-Agent"));
        Assert.Equal(name == "calls.events" ? "text/event-stream" : "application/json", request.Header("Accept"));

        if (name == "knowledge_bases.documents.upload")
        {
            Assert.StartsWith("multipart/form-data; boundary=", request.Header("Content-Type"), StringComparison.Ordinal);
        }
        else if (item.Body is null)
        {
            Assert.Null(request.Body);
        }
        else
        {
            Assert.Equal(item.Body, request.BodyText);
            Assert.Equal("application/json", request.Header("Content-Type"));
        }

        switch (result)
        {
            case ApiResponse response:
                Assert.Equal(204, response.StatusCode);
                break;
            case NexaVoxaModel model:
                Assert.Equal("req_table", model.Response!.RequestId);
                break;
            default:
                var page = result.GetType().GetProperty("Response")!.GetValue(result) as ApiResponse;
                Assert.Equal("req_table", page!.RequestId);
                Assert.Equal(operation.Paged, result.GetType().IsGenericType && result.GetType().GetGenericTypeDefinition() == typeof(Page<>));
                break;
        }
    }
}
