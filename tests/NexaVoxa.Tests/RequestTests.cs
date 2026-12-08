using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>What goes on the wire: URL, query, headers, body, idempotency.</summary>
public class RequestTests
{
    private const string AgentJson = "{\"id\":1,\"object\":\"agent\"}";
    private const string CallJson = "{\"id\":\"call_1\",\"object\":\"call\"}";

    [Fact]
    public async Task Headers_are_sent_in_the_python_order()
    {
        using var t = new TestClient(o => o.DefaultHeaders = new Dictionary<string, string> { ["X-Team"] = "ops" });
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(RetryTests.NewCall());

        var request = t.Single;
        Assert.Equal("POST", request.Method);
        Assert.Equal("https://api.example.test/v1/calls", request.Uri.ToString());
        Assert.Equal("application/json", request.Header("Accept"));
        Assert.Equal("nexavoxa-dotnet/" + NexaVoxaClient.LibraryVersion, request.Header("User-Agent"));
        Assert.Equal("Bearer " + TestClient.ApiKey, request.Header("Authorization"));
        Assert.Equal("ops", request.Header("X-Team"));
        Assert.Equal("application/json", request.Header("Content-Type"));
        Assert.Equal(request.Body!.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), request.Header("Content-Length"));
        Assert.Equal("{\"agent_id\":1,\"to\":\"+14155550100\"}", request.BodyText);
    }

    [Fact]
    public async Task A_read_sends_no_body_and_no_idempotency_key()
    {
        using var t = new TestClient();
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(7);
        var request = t.Single;
        Assert.Equal("GET", request.Method);
        Assert.Equal("/v1/agents/7", request.PathAndQuery);
        Assert.Null(request.Body);
        Assert.Null(request.Header("Idempotency-Key"));
        Assert.Null(request.Header("Content-Type"));
    }

    [Fact]
    public async Task Path_ids_are_percent_encoded()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"pn_1\"}");
        await t.Client.PhoneNumbers.AssignAsync("+1 415/55?#", new PhoneNumberAssignParams { AgentId = 3 });
        Assert.Equal("/v1/phone-numbers/%2B1%20415%2F55%3F%23/assign", t.Single.Uri.AbsolutePath + t.Single.Uri.Query + t.Single.Uri.Fragment);
        Assert.Equal("https://api.example.test/v1/phone-numbers/%2B1%20415%2F55%3F%23/assign", t.Single.Uri.AbsoluteUri);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(".")]
    [InlineData("..")]
    [InlineData(null)]
    public void Empty_or_dot_ids_are_refused_before_sending(string? id)
    {
        using var t = new TestClient();
        var error = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.GetAsync(id!); });
        Assert.Equal($"call_id must not be empty, '.' or '..' (got '{id}').", Messages.Plain(error));
        Assert.Empty(t.Requests);
    }

    [Fact]
    public async Task Query_values_are_encoded_and_null_filters_are_left_out()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"data\":[],\"has_more\":false}");
        await t.Client.Calls.ListAsync(new CallListParams
        {
            Limit = 5,
            AgentId = 9,
            To = "+14155550100",
            Status = CallStatus.Completed,
            CreatedAfter = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero),
            CreatedBefore = new DateTimeOffset(2026, 1, 2, 3, 4, 5, 123, TimeSpan.FromHours(5)),
        });
        Assert.Equal(
            "/v1/calls?limit=5&agent_id=9&status=completed&created_after=2026-01-02T03%3A04%3A05%2B00%3A00"
            + "&created_before=2026-01-02T03%3A04%3A05.123%2B05%3A00&to=%2B14155550100",
            t.Single.PathAndQuery);
    }

    [Fact]
    public async Task Usage_days_booleans_and_extra_query()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"usage\"}");
        await t.Client.Billing.GetUsageAsync(
            new UsageParams { From = new DateTime(2026, 11, 1, 23, 59, 0), To = new DateTime(2026, 11, 30), GroupBy = UsageGroupBy.Agent },
            new RequestOptions { ExtraQuery = new Dictionary<string, object?> { ["group_by"] = "day", ["debug"] = true, ["n"] = 1.5 } });
        Assert.Equal("/v1/billing/usage?from=2026-11-01&to=2026-11-30&group_by=day&debug=true&n=1.5", t.Single.PathAndQuery);
    }

    [Fact]
    public async Task Reply_status_joins_the_numbers()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"twilioConnected\":true}").Json(200, "{}");
        var status = await t.Client.PhoneNumbers.GetReplyStatusAsync(new[] { "+14155550100", "+14155550101" });
        await t.Client.PhoneNumbers.GetReplyStatusAsync("+1,+2");
        Assert.True(status.TwilioConnected);
        Assert.Equal("/v1/phone-numbers/replies?numbers=%2B14155550100%2C%2B14155550101", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/phone-numbers/replies?numbers=%2B1%2C%2B2", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Unset_fields_are_left_out_and_null_is_sent_where_the_api_takes_it()
    {
        using var t = new TestClient();
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.UpdateAsync(1, new AgentUpdateParams
        {
            WelcomeMessage = null,
            KnowledgeBaseId = null,
            Tts = new AgentTtsParams { Speed = 1.1, PronunciationHints = new Dictionary<string, string> { ["NexaVoxa"] = "nexa voxa" } },
            CaptureFields = new[] { new AgentCaptureFieldParams { Key = "email", Label = "Email address", Type = null } },
        });
        Assert.Equal(
            "{\"welcome_message\":null,\"knowledge_base_id\":null,\"tts\":{\"speed\":1.1,\"pronunciation_hints\":{\"NexaVoxa\":\"nexa voxa\"}},"
            + "\"capture_fields\":[{\"key\":\"email\",\"label\":\"Email address\"}]}",
            t.Single.BodyText);
    }

    [Fact]
    public async Task An_empty_body_is_an_empty_object_and_extra_body_replaces_fields()
    {
        using var t = new TestClient();
        t.Handler.Json(200, AgentJson).Json(200, AgentJson);
        await t.Client.Agents.CreateAsync();
        await t.Client.Agents.CreateAsync(
            new AgentCreateParams { Name = "A", Language = "en" },
            new RequestOptions { ExtraBody = new Dictionary<string, object?> { ["name"] = "B", ["beta"] = new[] { 1, 2 } } });
        Assert.Equal("{}", t.Requests[0].BodyText);
        Assert.Equal("{\"name\":\"B\",\"language\":\"en\",\"beta\":[1,2]}", t.Requests[1].BodyText);
    }

    [Fact]
    public async Task Methods_without_a_body_send_none_unless_extra_body_is_set()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":5}").Json(200, "{\"id\":5}");
        await t.Client.Campaigns.StartAsync(5);
        await t.Client.Campaigns.PauseAsync(5, new RequestOptions { ExtraBody = new Dictionary<string, object?> { ["reason"] = "x" } });
        Assert.Null(t.Requests[0].Body);
        Assert.NotNull(t.Requests[0].Header("Idempotency-Key"));
        Assert.Equal("{\"reason\":\"x\"}", t.Requests[1].BodyText);
        Assert.Equal("application/json", t.Requests[1].Header("Content-Type"));
    }

    [Fact]
    public async Task Numbers_are_sent_in_the_shortest_form_that_reads_back_the_same()
    {
        // .NET Framework's System.Text.Json writes 1.1 as 1.1000000000000001; the library does not.
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":5}");
        await t.Client.Campaigns.PauseAsync(
            5,
            new RequestOptions
            {
                ExtraBody = new Dictionary<string, object?>
                {
                    ["a"] = 1.1,
                    ["b"] = 0.1 + 0.2,
                    ["c"] = 1e21,
                    ["d"] = 1.1f,
                    ["e"] = 100.0,
                    ["f"] = -2.5,
                    ["g"] = 1.1m,
                },
            });
        Assert.Equal(
            "{\"a\":1.1,\"b\":0.30000000000000004,\"c\":1E+21,\"d\":1.1,\"e\":100,\"f\":-2.5,\"g\":1.1}",
            t.Single.BodyText);
    }

    [Fact]
    public async Task Text_is_sent_as_utf8_not_escaped()
    {
        using var t = new TestClient();
        t.Handler.Json(200, CallJson);
        var body = RetryTests.NewCall();
        body.ContactName = "José <b> \"Ω\" ü";
        await t.Client.Calls.CreateAsync(body);
        Assert.Contains("\"contact_name\":\"José <b> \\\"Ω\\\" ü\"", t.Single.BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dates_in_a_body_are_iso_8601_with_the_offset()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":1}");
        await t.Client.Campaigns.CreateAsync(new CampaignCreateParams
        {
            Name = "C",
            AgentId = 2,
            Contacts = new[] { new CampaignContactParams { To = "+14155550100", Variables = new Dictionary<string, object?> { ["n"] = 1 } } },
            ScheduledAt = new DateTimeOffset(2026, 12, 24, 9, 30, 0, TimeSpan.FromHours(-5)),
            Start = true,
        });
        Assert.Equal(
            "{\"name\":\"C\",\"agent_id\":2,\"contacts\":[{\"to\":\"+14155550100\",\"variables\":{\"n\":1}}],"
            + "\"scheduled_at\":\"2026-12-24T09:30:00-05:00\",\"start\":true}",
            t.Single.BodyText);
    }

    [Fact]
    public void Required_fields_are_checked_before_sending()
    {
        using var t = new TestClient();
        var error = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(new CallCreateParams { AgentId = 1 }); });
        Assert.Equal("CallCreateParams: to is required.", error.Message);

        var nested = Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Campaigns.CreateAsync(new CampaignCreateParams
            {
                Name = "C",
                AgentId = 1,
                Contacts = new[] { new CampaignContactParams { Name = "No number" } },
            });
        });
        Assert.Equal("CampaignContactParams: to is required.", nested.Message);

        var nullItem = Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Campaigns.CreateAsync(new CampaignCreateParams { Name = "C", AgentId = 1, Contacts = new CampaignContactParams[] { null! } });
        });
        Assert.Equal("CampaignCreateParams: contacts has a null item.", nullItem.Message);

        Assert.Throws<ArgumentNullException>(() => { _ = t.Client.Calls.CreateAsync(null!); });
        Assert.Empty(t.Requests);
    }

    [Fact]
    public void Values_json_cannot_hold_are_refused()
    {
        using var t = new TestClient();
        var body = RetryTests.NewCall();
        body.Metadata = new Dictionary<string, object?> { ["when"] = TimeSpan.FromSeconds(1) };
        var error = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(body); });
        Assert.StartsWith("Can't send a TimeSpan as JSON", error.Message, StringComparison.Ordinal);

        body.Metadata = new Dictionary<string, object?> { ["x"] = double.NaN };
        Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(body); });
    }

    [Fact]
    public async Task Json_elements_nodes_and_dictionaries_are_sent_as_they_are()
    {
        using var t = new TestClient();
        t.Handler.Json(200, CallJson);
        var body = RetryTests.NewCall();
        body.Variables = new Dictionary<string, object?>
        {
            ["element"] = System.Text.Json.JsonDocument.Parse("{\"a\":[1,null]}").RootElement,
            ["node"] = System.Text.Json.Nodes.JsonNode.Parse("{\"b\":true}"),
            ["hash"] = new System.Collections.Hashtable { ["c"] = 1.5m },
            ["guid"] = Guid.Empty,
            ["big"] = ulong.MaxValue,
        };
        await t.Client.Calls.CreateAsync(body);
        Assert.Contains(
            "\"variables\":{\"element\":{\"a\":[1,null]},\"node\":{\"b\":true},\"hash\":{\"c\":1.5},"
            + "\"guid\":\"00000000-0000-0000-0000-000000000000\",\"big\":18446744073709551615}",
            t.Single.BodyText,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task Your_idempotency_key_is_sent_and_checked()
    {
        using var t = new TestClient();
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = "order-1234" });
        Assert.Equal("order-1234", t.Single.Header("Idempotency-Key"));

        Assert.Equal(
            "IdempotencyKey must not be blank.",
            FirstLine(Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = "  " }); })));
        Assert.Equal(
            "IdempotencyKey must be printable ASCII (letters, digits, '-' and '_' are safest).",
            FirstLine(Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = "clé" }); })));
        Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = "a\nb" }); });
    }

    [Theory]
    [InlineData(" order-1")]
    [InlineData("order-1 ")]
    [InlineData("\torder-1")]
    public void An_idempotency_key_with_whitespace_around_it_is_refused(string key)
    {
        // HTTP drops it, so the API would keep another key than yours.
        using var t = new TestClient();
        var error = Assert.Throws<ArgumentException>(() => { _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = key }); });
        Assert.Equal("IdempotencyKey must not start or end with whitespace.", FirstLine(error));
        var header = Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { ExtraHeaders = new Dictionary<string, string> { ["Idempotency-Key"] = key } });
        });
        Assert.Equal("IdempotencyKey must not start or end with whitespace.", FirstLine(header));
        Assert.Empty(t.Requests);
    }

    [Fact]
    public async Task An_idempotency_key_is_at_most_255_characters()
    {
        using var t = new TestClient();
        t.Handler.Json(200, CallJson);
        var longest = new string('k', 255);
        await t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = longest });
        Assert.Equal(longest, t.Single.Header("Idempotency-Key"));

        var error = Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { IdempotencyKey = longest + "k" });
        });
        Assert.Equal("IdempotencyKey must be at most 255 characters (got 256).", FirstLine(error));
        Assert.Single(t.Requests);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("PATCH")]
    [InlineData("GET")]
    public async Task No_request_asks_the_server_to_confirm_before_the_body(string method)
    {
        // .NET Framework otherwise sends "Expect: 100-continue" on a POST or a PATCH.
        using var t = new TestClient();
        bool? expectContinue = true;
        t.Handler.Enqueue((request, _) =>
        {
            expectContinue = request.Headers.ExpectContinue;
            return Task.FromResult(Responses.Json(200, method == "POST" ? CallJson : AgentJson));
        });

        switch (method)
        {
            case "POST":
                await t.Client.Calls.CreateAsync(RetryTests.NewCall());
                break;
            case "PATCH":
                await t.Client.Agents.UpdateAsync(1, new AgentUpdateParams { Name = "Front desk" });
                break;
            default:
                await t.Client.Agents.GetAsync(1);
                break;
        }

        Assert.False(expectContinue);
        Assert.Null(t.Single.Header("Expect"));
    }

    [Fact]
    public void An_idempotency_key_on_a_method_that_takes_none_is_refused()
    {
        using var t = new TestClient();
        var error = Assert.Throws<ArgumentException>(() => { _ = t.Client.Agents.GetAsync(1, new RequestOptions { IdempotencyKey = "k" }); });
        Assert.StartsWith("Agents.GetAsync (GET /v1/agents/{agent_id}) does not take an Idempotency-Key.", error.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Calls.CreateBrowserAsync(new BrowserCallCreateParams { PublicKey = "pk_1" }, new RequestOptions { IdempotencyKey = "k" });
        });
    }

    [Fact]
    public async Task Extra_headers_replace_the_key_in_any_letter_case_and_are_checked()
    {
        using var t = new TestClient();
        t.Handler.Json(200, CallJson);
        await t.Client.Calls.CreateAsync(
            RetryTests.NewCall(),
            new RequestOptions
            {
                IdempotencyKey = "mine",
                ExtraHeaders = new Dictionary<string, string> { ["idempotency-KEY"] = "theirs", ["Accept"] = "text/plain", ["X-Trace"] = "1" },
            });
        var request = t.Single;
        Assert.Equal("theirs", request.Header("Idempotency-Key"));
        Assert.Equal("text/plain", request.Header("Accept"));
        Assert.Equal("1", request.Header("X-Trace"));
        Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.Calls.CreateAsync(RetryTests.NewCall(), new RequestOptions { ExtraHeaders = new Dictionary<string, string> { ["Idempotency-Key"] = "" } });
        });
    }

    [Fact]
    public async Task The_browser_call_sends_no_api_key_and_sets_the_origin()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"call_9\",\"token\":\"tok\"}");
        var call = await t.Client.Calls.CreateBrowserAsync(new BrowserCallCreateParams
        {
            PublicKey = "pk_live_1",
            Origin = "https://www.example.com",
            Metadata = new Dictionary<string, object?> { ["page"] = "/pricing" },
        });
        var request = t.Single;
        Assert.Equal("/v1/calls/web/browser", request.PathAndQuery);
        Assert.Null(request.Header("Authorization"));
        Assert.Null(request.Header("Idempotency-Key"));
        Assert.Equal("https://www.example.com", request.Header("Origin"));
        Assert.Equal("application/json", request.Header("Content-Type"));
        Assert.Equal("{\"public_key\":\"pk_live_1\",\"metadata\":{\"page\":\"/pricing\"}}", request.BodyText);
        Assert.Equal("tok", call.Token);
    }

    [Fact]
    public async Task The_webhook_test_sends_its_event_in_the_query_and_no_body()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"delivery_id\":\"whd_1\",\"event\":\"call.started\"}");
        var result = await t.Client.Webhooks.TestAsync("whep_1", new WebhookTestParams { Event = "call.started" });
        Assert.Equal("/v1/webhook-endpoints/whep_1/test?event=call.started", t.Single.PathAndQuery);
        Assert.Null(t.Single.Body);
        Assert.Equal("whd_1", result.DeliveryId);
    }

    [Fact]
    public void Request_options_are_checked()
    {
        using var t = new TestClient();
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = t.Client.Agents.GetAsync(1, new RequestOptions { Timeout = TimeSpan.FromSeconds(-1) }); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = t.Client.Agents.GetAsync(1, new RequestOptions { Timeout = TimeSpan.FromDays(30) }); });
        Assert.Throws<ArgumentOutOfRangeException>(() => { _ = t.Client.Agents.GetAsync(1, new RequestOptions { MaxRetries = -1 }); });
        Assert.Empty(t.Requests);
    }

    [Fact]
    public async Task An_infinite_timeout_is_allowed()
    {
        using var t = new TestClient(o => o.Timeout = System.Threading.Timeout.InfiniteTimeSpan);
        t.Handler.Json(200, AgentJson);
        var agent = await t.Client.Agents.GetAsync(1, new RequestOptions { Timeout = System.Threading.Timeout.InfiniteTimeSpan });
        Assert.Equal(1, agent.Id);
    }

    [Fact]
    public async Task A_base_url_with_a_path_keeps_it()
    {
        using var t = new TestClient(o => o.BaseUrl = " https://gateway.example.test/nexavoxa/ ");
        t.Handler.Json(200, AgentJson);
        await t.Client.Agents.GetAsync(1);
        Assert.Equal("https://gateway.example.test/nexavoxa/v1/agents/1", t.Single.Uri.ToString());
        Assert.Equal("https://gateway.example.test/nexavoxa", t.Client.BaseUrl);
    }

    [Fact]
    public async Task Concurrent_requests_share_the_client_and_get_their_own_keys()
    {
        using var t = new TestClient();
        t.Handler.Fallback = (_, _) => Task.FromResult(Responses.Json(200, CallJson));
        var calls = Enumerable.Range(0, 50).Select(_ => t.Client.Calls.CreateAsync(RetryTests.NewCall())).ToArray();
        await Task.WhenAll(calls);
        Assert.Equal(50, t.Requests.Count);
        Assert.Equal(50, t.Requests.Select(r => r.Header("Idempotency-Key")).Distinct().Count());
    }

    private static string FirstLine(Exception error) => Messages.Plain(error);
}
