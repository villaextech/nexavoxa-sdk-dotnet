using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>Contacts, messages, conversations, SIP trunks, numbers' new routes and live call controls.</summary>
public class MessagingTests
{
    [Fact]
    public async Task Conversations_page_by_the_place_the_api_sends_not_by_an_id()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"id\":5},{\"id\":4}],\"has_more\":true,\"next_starting_after\":\"p_2\"}")
            .Json(200, "{\"object\":\"list\",\"data\":[{\"id\":2}],\"has_more\":false,\"next_starting_after\":null}");

        var page = await t.Client.Conversations.ListAsync(new ConversationListParams { Limit = 2 });
        Assert.Equal("p_2", page.NextStartingAfter);
        var ids = new List<long>();
        await foreach (var conversation in page)
        {
            ids.Add(conversation.Id);
        }

        Assert.Equal(new long[] { 5, 4, 2 }, ids);
        Assert.Equal("/v1/conversations?limit=2", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/conversations?limit=2&starting_after=p_2", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task A_conversation_page_with_more_but_no_place_ends_the_list()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"id\":5}],\"has_more\":true}");
        var all = new List<Conversation>();
        await foreach (var conversation in t.Client.Conversations.ListAutoPagingAsync())
        {
            all.Add(conversation);
        }

        Assert.Single(all);
        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task A_conversations_items_are_paged_through_get()
    {
        using var t = new TestClient();
        t.Handler.Json(
                200,
                "{\"id\":3,\"object\":\"conversation\",\"default_channel\":\"sms\",\"items\":{\"object\":\"list\",\"data\":["
                + "{\"object\":\"conversation_item\",\"type\":\"message\",\"created_at\":\"2026-12-02T15:14:20.118404Z\",\"message\":{\"id\":9,\"body\":\"Hi\",\"direction\":\"inbound\"}},"
                + "{\"type\":\"call\",\"call\":{\"id\":null,\"content_visible\":false,\"duration_secs\":61.5}}"
                + "],\"has_more\":true,\"next_starting_after\":\"i_2\"}}")
            .Json(
                200,
                "{\"id\":3,\"items\":{\"object\":\"list\",\"data\":[{\"type\":\"note\",\"note\":{\"id\":4,\"body\":\"VIP\",\"author\":\"Sam\"}},"
                + "{\"type\":\"missed_call\",\"missed_call\":{\"id\":5,\"texted_back\":true}}],\"has_more\":false,\"next_starting_after\":null}}");

        var items = new List<ConversationItem>();
        await foreach (var item in t.Client.Conversations.ListItemsAutoPagingAsync(3, new ConversationItemListParams { Limit = 2 }))
        {
            items.Add(item);
        }

        Assert.Equal(new[] { "message", "call", "note", "missed_call" }, items.Select(i => i.Type));
        Assert.Equal(9, items[0].Message!.Id);
        Assert.Equal("Hi", items[0].Message!.Body);
        Assert.Null(items[1].Call!.Id);
        Assert.False(items[1].Call!.ContentVisible);
        Assert.Equal(61.5, items[1].Call!.DurationSecs);
        Assert.Equal("VIP", items[2].Note!.Body);
        Assert.True(items[3].MissedCall!.TextedBack);
        Assert.Equal("/v1/conversations/3?limit=2", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/conversations/3?limit=2&starting_after=i_2", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Get_returns_the_conversation_with_one_page_of_items()
    {
        using var t = new TestClient();
        t.Handler.Json(
            200,
            "{\"id\":3,\"object\":\"conversation\",\"contact\":{\"id\":3,\"display_name\":\"Maria\",\"sms_opted_out\":false},"
            + "\"unread_count\":2,\"read_up_to\":\"2026-12-02T15:14:20Z\",\"reply_channels\":[{\"channel\":\"sms\",\"can_reply\":false,\"reason\":\"opted_out\"}],"
            + "\"items\":{\"object\":\"list\",\"data\":[],\"has_more\":true,\"next_starting_after\":\"i_2\"}}");

        var conversation = await t.Client.Conversations.GetAsync(3);

        Assert.Equal("/v1/conversations/3", t.Single.PathAndQuery);
        Assert.Equal("Maria", conversation.Contact!.DisplayName);
        Assert.Equal(2, conversation.UnreadCount);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 15, 14, 20, TimeSpan.Zero), conversation.ReadUpTo);
        Assert.False(Assert.Single(conversation.ReplyChannels!).CanReply);
        Assert.Equal("i_2", conversation.Items!.NextStartingAfter);
        Assert.True(conversation.Items.HasMore);
    }

    [Fact]
    public async Task Items_paging_refuses_an_answer_without_items()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":3,\"items\":null}");
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(async () =>
        {
            await foreach (var item in t.Client.Conversations.ListItemsAutoPagingAsync(3))
            {
            }
        });
        Assert.Equal("Expected an object with a list object in items.", error.ApiMessage);
    }

    [Fact]
    public async Task Marking_read_sends_an_empty_body_or_the_time()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":3,\"object\":\"conversation\",\"unread_count\":0,\"last_read_at\":\"2026-12-02T15:14:20Z\"}")
            .Json(200, "{\"id\":3,\"unread_count\":1}");

        var now = await t.Client.Conversations.MarkReadAsync(3);
        await t.Client.Conversations.MarkReadAsync(3, new ConversationReadParams { UpTo = new DateTimeOffset(2026, 12, 2, 15, 14, 20, TimeSpan.Zero) });

        Assert.Equal(0, now.UnreadCount);
        Assert.Equal("{}", t.Requests[0].BodyText);
        Assert.Equal("{\"up_to\":\"2026-12-02T15:14:20+00:00\"}", t.Requests[1].BodyText);
    }

    [Fact]
    public async Task A_patch_sends_only_the_fields_set_and_null_where_the_api_takes_it()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":3}").Json(200, "{\"id\":\"ST_1\"}");

        await t.Client.Contacts.UpdateAsync(3, new ContactUpdateParams { Name = null, Tags = new[] { "vip" } });
        await t.Client.PhoneNumbers.UpdateAsync("ST_1", new PhoneNumberUpdateParams { InboundConfigUrl = null });

        Assert.Equal("PATCH", t.Requests[0].Method);
        Assert.Equal("{\"name\":null,\"tags\":[\"vip\"]}", t.Requests[0].BodyText);
        Assert.Equal("PATCH", t.Requests[1].Method);
        Assert.Equal("{\"inbound_config_url\":null}", t.Requests[1].BodyText);
        Assert.All(t.Requests, r => Assert.NotNull(r.Header("Idempotency-Key")));
    }

    [Fact]
    public async Task Mute_and_unmute_send_an_empty_body_for_the_agent()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"cmd_1\",\"object\":\"call_action\",\"action\":\"mute\",\"status\":\"done\",\"agent_muted\":true,\"caller_muted\":false,\"sandbox\":false}")
            .Json(200, "{\"id\":\"cmd_2\",\"action\":\"unmute\",\"agent_muted\":false}");

        var muted = await t.Client.Calls.MuteAsync("call_1");
        await t.Client.Calls.UnmuteAsync("call_1", new CallMuteParams { Target = MuteTarget.Agent });

        Assert.Equal("{}", t.Requests[0].BodyText);
        Assert.Equal("{\"target\":\"agent\"}", t.Requests[1].BodyText);
        Assert.True(muted.AgentMuted);
        Assert.False(muted.CallerMuted);
        Assert.Equal("done", muted.Status);
        Assert.Equal("cmd_1", muted.Id);
    }

    [Fact]
    public void Live_call_controls_need_their_body()
    {
        using var t = new TestClient();
        Assert.Throws<ArgumentNullException>(() => { _ = t.Client.Calls.SayAsync("call_1", null!); });
        Assert.Throws<ArgumentNullException>(() => { _ = t.Client.Calls.TransferAsync("call_1", null!); });
        var say = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.SayAsync("call_1", new CallSayParams { EndAfter = true }); });
        Assert.Equal("CallSayParams: text is required.", say.Message);
        var transfer = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.TransferAsync("call_1", new CallTransferParams()); });
        Assert.Equal("CallTransferParams: to is required.", transfer.Message);
        Assert.Empty(t.Requests);
    }

    [Fact]
    public async Task The_opt_out_status_sends_the_number_encoded()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"opt_out_status\",\"number\":\"+14155550123\",\"opted_out\":true,\"opted_out_at\":\"2026-12-01T09:00:00Z\"}");

        var status = await t.Client.Messages.GetOptOutStatusAsync("+14155550123");

        Assert.Equal("/v1/messages/opt-out-status?number=%2B14155550123", t.Single.PathAndQuery);
        Assert.True(status.OptedOut);
        Assert.Equal("+14155550123", status.Number);
        Assert.NotNull(status.OptedOutAt);
        Assert.Throws<ArgumentNullException>(() => { _ = t.Client.Messages.GetOptOutStatusAsync(null!); });
    }

    [Fact]
    public async Task A_message_reads_its_error_and_a_sandbox_id()
    {
        using var t = new TestClient();
        t.Handler.Json(
            201,
            "{\"id\":2147483648123,\"object\":\"message\",\"channel\":\"sms\",\"direction\":\"outbound\",\"from\":\"+14155550100\","
            + "\"to\":\"+14155550123\",\"contact_id\":3,\"body\":\"Hi\",\"status\":\"failed\",\"error\":{\"code\":21610,\"message\":\"Unsubscribed.\"},"
            + "\"source\":\"api\",\"sandbox\":true,\"created_at\":\"2026-12-01T09:00:00Z\"}");

        var message = await t.Client.Messages.SendAsync(new MessageSendParams { To = "+14155550123", Body = "Hi" });

        Assert.Equal(2147483648123, message.Id);
        Assert.Equal(MessageStatus.Failed, message.Status);
        Assert.Equal(21610, message.Error!.Code);
        Assert.Equal("Unsubscribed.", message.Error.Message);
        Assert.Equal(3, message.ContactId);
        Assert.True(message.Sandbox);
        Assert.NotNull(t.Single.Header("Idempotency-Key"));
    }

    [Fact]
    public async Task Messages_filter_by_time_and_page_by_id()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"id\":9},{\"id\":8}],\"has_more\":true}")
            .Json(200, "{\"object\":\"list\",\"data\":[],\"has_more\":false}");

        var ids = new List<long>();
        await foreach (var message in t.Client.Messages.ListAutoPagingAsync(new MessageListParams
        {
            Number = "+14155550123",
            Status = MessageStatus.Delivered,
            CreatedBefore = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.FromHours(5)),
        }))
        {
            ids.Add(message.Id);
        }

        Assert.Equal(new long[] { 9, 8 }, ids);
        Assert.Equal(
            "/v1/messages?number=%2B14155550123&status=delivered&created_before=2026-12-01T09%3A00%3A00%2B05%3A00",
            t.Requests[0].PathAndQuery);
        Assert.EndsWith("&starting_after=8", t.Requests[1].PathAndQuery, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_contact_you_had_comes_back_with_created_false()
    {
        using var t = new TestClient();
        t.Handler.Json(
            200,
            "{\"id\":3,\"object\":\"contact\",\"name\":\"Maria Lopez\",\"display_name\":\"Maria Lopez\",\"phone\":\"+14155550123\","
            + "\"email\":\"maria@example.com\",\"status\":\"customer\",\"tags\":[\"vip\"],\"sms_opted_out\":false,\"call_count\":4,"
            + "\"notes\":\"Afternoons.\",\"created\":false}");

        var contact = await t.Client.Contacts.CreateAsync(new ContactCreateParams { Email = "maria@example.com", Name = "Maria Lopez" });

        Assert.Equal("{\"email\":\"maria@example.com\",\"name\":\"Maria Lopez\"}", t.Single.BodyText);
        Assert.False(contact.Created);
        Assert.Equal(ContactStatus.Customer, contact.Status);
        Assert.Equal(new[] { "vip" }, contact.Tags);
        Assert.Equal(4, contact.CallCount);
        Assert.Equal("Afternoons.", contact.Notes);
    }

    [Fact]
    public async Task Contacts_filter_and_page_by_id()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"id\":7}],\"has_more\":true}")
            .Json(200, "{\"object\":\"list\",\"data\":[{\"id\":6}],\"has_more\":false}");

        var page = await t.Client.Contacts.ListAsync(new ContactListParams { Status = ContactStatus.New, StartingAfter = 8 });
        var next = await page.GetNextPageAsync();

        Assert.Equal(6, Assert.Single(next.Data).Id);
        Assert.Equal("/v1/contacts?status=new&starting_after=8", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/contacts?status=new&starting_after=7", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task A_sip_trunk_says_whether_it_has_a_password_but_never_what_it_is()
    {
        using var t = new TestClient();
        t.Handler.Json(
                201,
                "{\"id\":\"ST_1\",\"object\":\"sip_trunk\",\"name\":\"Main line\",\"address\":\"example.pstn.twilio.com\","
                + "\"numbers\":[\"+14155550100\"],\"auth_username\":\"nexavoxa\",\"has_password\":true}")
            .Json(200, "{\"object\":\"list\",\"data\":[{\"id\":\"ST_1\"},{\"id\":\"ST_2\"}]}");

        var trunk = await t.Client.SipTrunks.CreateAsync(new SipTrunkCreateParams
        {
            Name = "Main line",
            Address = "example.pstn.twilio.com",
            PhoneNumber = "+14155550100",
            AuthUsername = "nexavoxa",
            AuthPassword = "pw_SECRET",
        });
        var all = await t.Client.SipTrunks.ListAsync();

        Assert.Equal(
            "{\"name\":\"Main line\",\"address\":\"example.pstn.twilio.com\",\"phone_number\":\"+14155550100\",\"auth_username\":\"nexavoxa\",\"auth_password\":\"pw_SECRET\"}",
            t.Requests[0].BodyText);
        Assert.True(trunk.HasPassword);
        Assert.Equal(new[] { "+14155550100" }, trunk.Numbers);
        Assert.Equal(new[] { "ST_1", "ST_2" }, all.Data.Select(x => x.Id));
        Assert.Equal("/v1/sip-trunks", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task The_inbound_config_test_reads_what_your_server_answered()
    {
        using var t = new TestClient();
        t.Handler.Json(
                200,
                "{\"object\":\"inbound_config_test\",\"ok\":true,\"error\":null,\"agent_id\":42,\"contact_name\":\"Maria\","
                + "\"variables\":{\"tier\":\"gold\"},\"overrides\":null,\"response_status\":200,\"duration_ms\":120,"
                + "\"request\":{\"id\":\"evt_1\",\"type\":\"call.inbound_config\",\"data\":{\"test\":true}}}")
            .Json(200, "{\"object\":\"inbound_config_test\",\"ok\":false,\"error\":\"timeout\",\"response_status\":null}");

        var result = await t.Client.PhoneNumbers.TestInboundConfigAsync("%2B1 not encoded twice");
        var failed = await t.Client.PhoneNumbers.TestInboundConfigAsync("ST_1", new InboundConfigTestParams { From = "+14155550123" });

        Assert.Equal("/v1/phone-numbers/%252B1%20not%20encoded%20twice/inbound-config/test", t.Requests[0].PathAndQuery);
        Assert.Equal("{}", t.Requests[0].BodyText);
        Assert.Equal("{\"from\":\"+14155550123\"}", t.Requests[1].BodyText);
        Assert.True(result.Ok);
        Assert.Equal(42, result.AgentId);
        Assert.Equal("gold", result.Variables!["tier"].GetString());
        Assert.Null(result.Overrides);
        Assert.Equal(120, result.DurationMs);
        Assert.Equal("evt_1", result.Request!.Id);
        Assert.False(failed.Ok);
        Assert.Equal("timeout", failed.Error);
        Assert.Null(failed.ResponseStatus);
    }

    [Fact]
    public async Task A_phone_number_shows_its_inbound_config_webhook()
    {
        using var t = new TestClient();
        t.Handler.Json(
            200,
            "{\"id\":\"ST_1\",\"numbers\":[\"+14155550100\"],\"agent_id\":null,\"inbound_config_url\":\"https://h.example/in\","
            + "\"inbound_config_last_error\":\"timeout\",\"inbound_config_last_error_at\":\"2026-12-01T09:00:00Z\"}");

        var number = await t.Client.PhoneNumbers.UnassignAsync("ST_1");

        Assert.Equal("POST", t.Single.Method);
        Assert.Null(t.Single.Body);
        Assert.Null(number.AgentId);
        Assert.Equal("https://h.example/in", number.InboundConfigUrl);
        Assert.Equal("timeout", number.InboundConfigLastError);
        Assert.NotNull(number.InboundConfigLastErrorAt);
        Assert.Null(number.InboundConfigSecret);
    }
}
