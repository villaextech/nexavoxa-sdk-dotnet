using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>
/// End-to-end tests against a running NexaVoxa API, with a SANDBOX key. Skipped unless both
/// <c>NEXAVOXA_E2E_BASE_URL</c> (e.g. http://127.0.0.1:8003) and <c>NEXAVOXA_E2E_API_KEY</c> are
/// set: the same names as the Python and Node.js libraries' tests. They are deliberately not the
/// client's own <c>NEXAVOXA_API_KEY</c> / <c>NEXAVOXA_BASE_URL</c>, so a key a developer keeps in
/// the environment never runs these tests by accident, and never against the default (live) API.
/// </summary>
/// <remarks>
/// <para>
/// Optional: <c>NEXAVOXA_E2E_AGENT_ID</c>, the agent to call (default: the first one listed).
/// </para>
/// <para>
/// The key must be a sandbox key (<c>nxa_test_...</c>): each test checks that before its first
/// request and fails otherwise, so a live key in the environment sends nothing. Sandbox calls are
/// simulated: nobody is telephoned and nothing is charged. Everything a test creates it deletes.
/// Nothing here starts a campaign, buys or registers a number, or opens a browser call (one is
/// never simulated: it opens a room and bills the agent's owner). Routes that need a carrier or
/// LiveKit are skipped when the API answers that it is not set up. CI leaves these out with
/// <c>--filter Category!=E2E</c>.
/// </para>
/// </remarks>
[Trait("Category", "E2E")]
public class E2ETests
{
    private const string To = "+14155550100";
    private const string Origin = "http://localhost:3000";

    private static readonly SemaphoreSlim AgentLock = new(1, 1);
    private static long? _agentId;

    [Fact]
    public async Task Lists_and_gets_agents()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var page = await client.Agents.ListAsync(new AgentListParams { Limit = 5 });
        Assert.NotEmpty(page.Data);
        var found = false;
        await foreach (var agent in client.Agents.ListAutoPagingAsync())
        {
            if (agent.Id == agentId)
            {
                found = true;
                break;
            }
        }

        Assert.True(found);
        var fetched = await client.Agents.GetAsync(agentId);
        Assert.Equal(agentId, fetched.Id);
        Assert.Equal("agent", fetched.Object);
        Assert.StartsWith("req_", fetched.Response!.RequestId, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Templates_and_options()
    {
        using var client = Client();
        var templates = await client.Agents.ListTemplatesAsync();
        Assert.NotNull(templates.Data);
        var options = await client.Agents.GetOptionsAsync();
        Assert.Equal("agent_options", options.Object);
        Assert.NotEmpty(options.GreetingModes!);
    }

    [Fact]
    public async Task A_sandbox_call_is_placed_read_and_erased()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var call = await client.Calls.CreateAsync(new CallCreateParams
        {
            AgentId = agentId,
            To = To,
            ContactName = "Maria Lopez",
            Metadata = new Dictionary<string, object?> { ["suite"] = "sdk-dotnet-e2e" },
        });
        Assert.StartsWith("call_", call.Id, StringComparison.Ordinal);
        Assert.Equal(agentId, call.AgentId);

        var fetched = await client.Calls.GetAsync(call.Id);
        Assert.Equal(call.Id, fetched.Id);
        Assert.Equal("sdk-dotnet-e2e", fetched.Metadata!["suite"].GetString());
        Assert.Contains(fetched.Status, new[] { CallStatus.Queued, CallStatus.InProgress, CallStatus.Completed, CallStatus.Failed });

        var found = await client.Calls.ListAsync(new CallListParams { AgentId = agentId, To = To, Limit = 5 });
        Assert.Contains(found.Data, c => c.Id == call.Id);
        Assert.All(found.Data, c => Assert.Equal(To, c.To));

        var outcome = await client.Calls.SetOutcomeAsync(call.Id, new CallOutcomeSetParams { Outcome = CallOutcomes.FollowUp, Detail = "SDK e2e" });
        Assert.Equal(CallOutcomes.FollowUp, outcome.Outcome!.Value);

        var erased = await client.Calls.EraseAsync(call.Id);
        Assert.True(erased.Erased);
    }

    [Fact]
    public async Task Calls_page_with_the_real_cursor()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        for (var i = 0; i < 3; i++)
        {
            await client.Calls.CreateAsync(new CallCreateParams
            {
                AgentId = agentId,
                To = To,
                Metadata = new Dictionary<string, object?> { ["suite"] = "paging" },
            });
        }

        var first = await client.Calls.ListAsync(new CallListParams { AgentId = agentId, Limit = 1 });
        Assert.True(first.HasMore);
        var walked = new List<string>();
        await foreach (var call in first)
        {
            walked.Add(call.Id);
            if (walked.Count == 3)
            {
                break;
            }
        }

        Assert.Equal(3, walked.Distinct().Count());
        var second = await first.GetNextPageAsync();
        Assert.Equal(walked[1], second.Data[0].Id);
    }

    [Fact]
    public async Task An_idempotency_replay_returns_the_same_call()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var options = new RequestOptions { IdempotencyKey = "sdk-e2e-" + Guid.NewGuid().ToString("N") };
        var first = await client.Calls.CreateAsync(new CallCreateParams { AgentId = agentId, To = To }, options);
        var again = await client.Calls.CreateAsync(new CallCreateParams { AgentId = agentId, To = To }, options);
        Assert.Equal(first.Id, again.Id);
        Assert.True(again.Response!.IdempotentReplayed);

        var reused = await Assert.ThrowsAsync<UnprocessableEntityException>(
            () => client.Calls.CreateAsync(new CallCreateParams { AgentId = agentId, To = "+14155550101" }, options));
        Assert.Equal("idempotency_key_reused", reused.Code);
    }

    [Fact]
    public async Task A_sandbox_web_call_has_no_room_to_join()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var web = await client.Calls.CreateWebAsync(new WebCallCreateParams { AgentId = agentId });
        Assert.StartsWith("call_", web.Id, StringComparison.Ordinal);
        Assert.Equal(CallDirection.Web, web.Direction);
        Assert.True(web.Sandbox);
        Assert.Null(web.Token);
        Assert.Null(web.Url);
        Assert.False(string.IsNullOrEmpty(web.RoomName));
    }

    [Fact]
    public async Task Not_found_is_a_NotFoundException()
    {
        using var client = Client();
        var error = await Assert.ThrowsAsync<NotFoundException>(() => client.Calls.GetAsync("call_000000000000000000000000"));
        Assert.Equal("not_found", error.Code);
        Assert.StartsWith("req_", error.RequestId, StringComparison.Ordinal);
        await Assert.ThrowsAsync<NotFoundException>(() => client.Agents.GetAsync(999_999_999));
    }

    [Fact]
    public async Task A_sandbox_call_has_no_recording()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var call = await client.Calls.CreateAsync(new CallCreateParams { AgentId = agentId, To = To });
        var error = await Assert.ThrowsAsync<NotFoundException>(() => client.Calls.GetRecordingAsync(call.Id));
        Assert.Equal("not_found", error.Code);
    }

    [Fact]
    public async Task A_bad_phone_number_is_a_validation_error()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var error = await Assert.ThrowsAsync<UnprocessableEntityException>(
            () => client.Calls.CreateAsync(new CallCreateParams { AgentId = agentId, To = "not-a-number" }));
        Assert.Equal("validation_error", error.Code);
        Assert.Contains("to", error.ApiMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_validation_error_lists_the_field()
    {
        using var client = Client();
        var error = await Assert.ThrowsAsync<UnprocessableEntityException>(
            () => client.Calls.CreateAsync(
                new CallCreateParams { AgentId = 1, To = To },
                new RequestOptions { ExtraBody = new Dictionary<string, object?> { ["agent_id"] = "not-an-id" } }));
        Assert.Equal("validation_error", error.Code);
        Assert.Equal(new[] { "agent_id" }, error.Errors.Select(e => e.Field));
    }

    [Fact]
    public async Task A_bad_key_is_an_AuthenticationException()
    {
        using (Client())
        {
        }

        using var bad = new NexaVoxaClient(new NexaVoxaClientOptions { ApiKey = "nxa_test_not_a_real_key_0000", MaxRetries = 0 });
        var error = await Assert.ThrowsAsync<AuthenticationException>(() => bad.Agents.ListAsync());
        Assert.Equal("unauthorized", error.Code);
    }

    [Fact]
    public async Task A_bad_cursor_is_a_bad_request()
    {
        using var client = Client();
        var error = await Assert.ThrowsAsync<BadRequestException>(
            () => client.Calls.ListAsync(new CallListParams { StartingAfter = "call_000000000000000000000000" }));
        Assert.Equal("bad_request", error.Code);
    }

    [Fact]
    public async Task Agent_lifecycle_and_web_keys()
    {
        using var client = Client();
        var templates = (await client.Agents.ListTemplatesAsync()).Data;
        if (templates is null || templates.Count == 0)
        {
            Assert.Skip("No agent template on this account.");
        }

        var agent = await client.Agents.CreateAsync(new AgentCreateParams { TemplateId = templates![0].Id, Name = "SDK e2e agent" });
        try
        {
            Assert.Equal("SDK e2e agent", agent.Name);
            var updated = await client.Agents.UpdateAsync(agent.Id, new AgentUpdateParams
            {
                MaxDurationSecs = 300,
                Conversation = new AgentConversationParams { IdleHangupSecs = 30 },
            });
            Assert.Equal(300, updated.MaxDurationSecs);
            Assert.Equal(30, updated.Conversation!.IdleHangupSecs);

            var key = await client.Agents.WebKeys.CreateAsync(
                agent.Id,
                new WebCallKeyCreateParams { AllowedOrigins = new[] { Origin }, Name = "SDK e2e" });
            try
            {
                Assert.StartsWith("pk_", key.PublicKey, StringComparison.Ordinal);
                Assert.Contains((await client.Agents.WebKeys.ListAsync(agent.Id)).Data, k => k.Id == key.Id);
                var changed = await client.Agents.WebKeys.UpdateAsync(agent.Id, key.Id, new WebCallKeyUpdateParams { DailyCallLimit = 7 });
                Assert.Equal(7, changed.DailyCallLimit);

                // Safe anywhere: an Origin the key does not allow is refused before any room
                // exists. The request carries no API key (a web page cannot keep one).
                var refused = await Assert.ThrowsAsync<PermissionDeniedException>(
                    () => client.Calls.CreateBrowserAsync(new BrowserCallCreateParams
                    {
                        PublicKey = key.PublicKey!,
                        Origin = "https://not-allowed.example",
                    }));
                Assert.Equal("forbidden", refused.Code);
            }
            finally
            {
                await client.Agents.WebKeys.DeleteAsync(agent.Id, key.Id);
            }

            Assert.DoesNotContain((await client.Agents.WebKeys.ListAsync(agent.Id)).Data, k => k.Id == key.Id);
        }
        finally
        {
            await client.Agents.DeleteAsync(agent.Id);
        }

        await Assert.ThrowsAsync<NotFoundException>(() => client.Agents.GetAsync(agent.Id));
    }

    [Fact]
    public async Task Webhook_endpoint_lifecycle()
    {
        using var client = Client();
        var eventTypes = await client.Webhooks.ListEventTypesAsync();
        Assert.Contains(eventTypes.Data, t => t.Event == "call.ended");

        var endpoint = await client.Webhooks.CreateAsync(new WebhookEndpointCreateParams
        {
            Url = "https://example.com/hook",
            Events = new[] { "call.ended" },
            Description = "SDK e2e",
        });
        try
        {
            Assert.StartsWith("whep_", endpoint.Id, StringComparison.Ordinal);
            Assert.StartsWith("whsec_", endpoint.Secret, StringComparison.Ordinal);
            Assert.Contains((await client.Webhooks.ListAsync()).Data, e => e.Id == endpoint.Id);

            var changed = await client.Webhooks.UpdateAsync(endpoint.Id, new WebhookEndpointUpdateParams { Events = new[] { "call.ended", "call.failed" } });
            Assert.Equal(new[] { "call.ended", "call.failed" }, changed.Events);
            Assert.Null(changed.Secret); // shown once, on create and rotate only

            var test = await client.Webhooks.TestAsync(endpoint.Id, new WebhookTestParams { Event = "call.started" });
            Assert.Equal("call.started", test.Event);
            Assert.False(string.IsNullOrEmpty(test.DeliveryId));

            var deliveries = await client.Webhooks.ListDeliveriesAsync(endpoint.Id);
            Assert.All(deliveries.Data, d => Assert.Equal(endpoint.Id, d.EndpointId));
            var delivered = false;
            await foreach (var delivery in deliveries)
            {
                delivered |= delivery.Id == test.DeliveryId;
            }

            Assert.True(delivered);
            var retried = await client.Webhooks.RetryDeliveryAsync(endpoint.Id, test.DeliveryId!);
            Assert.Equal(test.DeliveryId, retried.Id);
            Assert.Equal(WebhookDeliveryStatus.Pending, retried.Status);

            var rotated = await client.Webhooks.RotateSecretAsync(endpoint.Id);
            Assert.False(string.IsNullOrEmpty(rotated.Secret));
            Assert.NotEqual(endpoint.Secret, rotated.Secret);

            // A delivery signed with the secret verifies locally.
            var body = Encoding.UTF8.GetBytes("{\"id\":\"whd_local\",\"object\":\"event\",\"event\":\"call.ended\",\"data\":{}}");
            var header = NexaVoxaWebhook.ComputeSignature(body, rotated.Secret!, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            Assert.Equal("whd_local", client.Webhooks.Verify(body, header, rotated.Secret!).Id);
        }
        finally
        {
            await client.Webhooks.DeleteAsync(endpoint.Id);
        }

        Assert.DoesNotContain((await client.Webhooks.ListAsync()).Data, e => e.Id == endpoint.Id);
    }

    [Fact]
    public async Task Knowledge_base_and_documents()
    {
        using var client = Client();
        var name = "SDK e2e " + Guid.NewGuid().ToString("N").Substring(0, 8);
        var kb = await client.KnowledgeBases.CreateAsync(new KnowledgeBaseCreateParams
        {
            Name = name,
            Text = "The clinic opens at 9 and closes at 5.",
        });
        try
        {
            Assert.Equal(name, kb.Name);
            Assert.Equal(kb.Id, (await client.KnowledgeBases.GetAsync(kb.Id)).Id);

            var uploaded = await client.KnowledgeBases.Documents.UploadAsync(
                kb.Id,
                FileUpload.FromBytes(Encoding.UTF8.GetBytes("Parking is free behind the building."), "parking.txt"),
                new DocumentUploadParams { Title = "Parking" });
            Assert.Equal(kb.Id, uploaded.KnowledgeBaseId);

            var added = await client.KnowledgeBases.Documents.AddAsync(
                kb.Id,
                new DocumentAddParams { Text = "Cleanings cost $90.", Title = "Prices", DocId = "prices" });
            Assert.Equal("prices", added.Id);

            var ids = new HashSet<string>();
            await foreach (var document in client.KnowledgeBases.Documents.ListAutoPagingAsync(kb.Id))
            {
                ids.Add(document.Id);
            }

            Assert.Contains(uploaded.Id, ids);
            Assert.Contains("prices", ids);
            Assert.Equal(uploaded.Id, (await client.KnowledgeBases.Documents.GetAsync(kb.Id, uploaded.Id)).Id);

            await client.KnowledgeBases.Documents.DeleteAsync(kb.Id, "prices");
            await Assert.ThrowsAsync<NotFoundException>(() => client.KnowledgeBases.Documents.GetAsync(kb.Id, "prices"));

            var listed = false;
            await foreach (var each in client.KnowledgeBases.ListAutoPagingAsync())
            {
                listed |= each.Id == kb.Id;
            }

            Assert.True(listed);
        }
        finally
        {
            await client.KnowledgeBases.DeleteAsync(kb.Id);
        }

        await Assert.ThrowsAsync<NotFoundException>(() => client.KnowledgeBases.GetAsync(kb.Id));
    }

    [Fact]
    public async Task A_campaign_draft_is_created_cancelled_and_deleted()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        var campaign = await client.Campaigns.CreateAsync(new CampaignCreateParams
        {
            Name = "SDK e2e draft",
            AgentId = agentId,
            Contacts = new[]
            {
                new CampaignContactParams { To = "+14155550100", Name = "Maria" },
                new CampaignContactParams { To = "+14155550101", Name = "Sam" },
            },
        });
        try
        {
            Assert.Equal("draft", campaign.Status);
            Assert.Equal(campaign.Id, (await client.Campaigns.GetAsync(campaign.Id)).Id);

            var listed = false;
            await foreach (var each in client.Campaigns.ListAutoPagingAsync())
            {
                listed |= each.Id == campaign.Id;
            }

            Assert.True(listed);

            var rows = new List<string>();
            await foreach (var row in client.Campaigns.ListResultsAutoPagingAsync(campaign.Id, new CampaignResultListParams { Limit = 1 }))
            {
                rows.Add(row.To);
            }

            Assert.Equal(new[] { "+14155550100", "+14155550101" }, rows);

            // Pause and resume refuse a draft before doing anything (409, not retried). The
            // suite never starts a campaign.
            var paused = await Assert.ThrowsAsync<ConflictException>(() => client.Campaigns.PauseAsync(campaign.Id));
            Assert.Equal("conflict", paused.Code);
            var resumed = await Assert.ThrowsAsync<ConflictException>(() => client.Campaigns.ResumeAsync(campaign.Id));
            Assert.Equal("conflict", resumed.Code);

            var cancelled = await client.Campaigns.CancelAsync(campaign.Id);
            Assert.Equal("cancelled", cancelled.Status);
            await Assert.ThrowsAsync<ConflictException>(() => client.Campaigns.CancelAsync(campaign.Id));
        }
        finally
        {
            await client.Campaigns.DeleteAsync(campaign.Id);
        }

        await Assert.ThrowsAsync<NotFoundException>(() => client.Campaigns.GetAsync(campaign.Id));
    }

    [Fact]
    public async Task Billing_reads()
    {
        using var client = Client();
        var balance = await client.Billing.GetBalanceAsync();
        Assert.Equal("balance", balance.Object);
        Assert.False(string.IsNullOrEmpty(balance.Currency));

        var byDay = await client.Billing.GetUsageAsync();
        Assert.Equal(UsageGroupBy.Day, byDay.GroupBy);
        Assert.False(string.IsNullOrEmpty(byDay.From));

        var byAgent = await client.Billing.GetUsageAsync(new UsageParams { GroupBy = UsageGroupBy.Agent });
        Assert.Equal(UsageGroupBy.Agent, byAgent.GroupBy);
    }

    [Fact]
    public async Task A_sandbox_top_up_link_is_a_placeholder()
    {
        using var client = Client();
        var link = await client.Billing.CreateTopUpLinkAsync(new TopUpLinkCreateParams { AmountCents = 500 });
        Assert.True(link.Sandbox);
    }

    [Fact]
    public async Task Reply_status()
    {
        using var client = Client();
        var status = await client.PhoneNumbers.GetReplyStatusAsync(new[] { To });
        Assert.NotNull(status.TwilioConnected);
    }

    [Fact]
    public async Task Phone_number_reads()
    {
        using var client = Client();
        try
        {
            var numbers = await client.PhoneNumbers.ListAsync();
            Assert.NotNull(numbers.Data);
        }
        catch (InternalServerException e)
        {
            Assert.Skip($"Phone numbers need LiveKit SIP, not reachable here ({e.Code}).");
        }
    }

    [Fact]
    public async Task Number_search_without_twilio_is_a_conflict()
    {
        using var client = Client();
        try
        {
            var found = await client.PhoneNumbers.SearchAvailableAsync(new AvailableNumberSearchParams { Country = "US", Limit = 1 });
            Assert.NotNull(found.Data);
        }
        catch (ConflictException e)
        {
            Assert.Equal("conflict", e.Code); // no Twilio account connected: the API's real answer
        }
    }

    [Fact]
    public async Task Enable_replies_on_a_number_we_do_not_own()
    {
        // The E.164 number travels in the path as %2B...; the API resolves it, then refuses:
        // 409 with no Twilio account connected, 404 when the number is not on that account.
        using var client = Client();
        var error = await Assert.ThrowsAnyAsync<ApiException>(() => client.PhoneNumbers.EnableRepliesAsync(To));
        Assert.True(error is ConflictException || error is NotFoundException, error.ToString());
    }

    [Fact]
    public async Task Assign_a_number_we_do_not_own()
    {
        using var client = Client();
        var agentId = await AgentIdAsync(client);
        try
        {
            await Assert.ThrowsAsync<NotFoundException>(
                () => client.PhoneNumbers.AssignAsync(To, new PhoneNumberAssignParams { AgentId = agentId }, new RequestOptions { MaxRetries = 0 }));
        }
        catch (Exception e) when (e is InternalServerException || e is ApiConnectionException)
        {
            Assert.Skip($"Assigning a number needs LiveKit SIP, not reachable here ({e.Message}).");
        }
    }

    /// <summary>
    /// A client from the environment, or a skip when no key is set. It refuses a key that is not
    /// a sandbox key before anything is sent.
    /// </summary>
    private static NexaVoxaClient Client()
    {
        var key = Environment.GetEnvironmentVariable("NEXAVOXA_E2E_API_KEY");
        var baseUrl = Environment.GetEnvironmentVariable("NEXAVOXA_E2E_BASE_URL");
        Assert.SkipWhen(
            string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(baseUrl),
            "NEXAVOXA_E2E_BASE_URL / NEXAVOXA_E2E_API_KEY not set: the E2E tests run only when you give a sandbox key and the API's address.");

        var client = new NexaVoxaClient(
            new NexaVoxaClientOptions { ApiKey = key, BaseUrl = baseUrl, MaxRetries = 3 });
        if (!client.IsSandbox)
        {
            client.Dispose();
            Assert.Fail("The E2E tests must run with a sandbox key (nxa_test_...): they create and delete things. Nothing was sent.");
        }

        return client;
    }

    private static async Task<long> AgentIdAsync(NexaVoxaClient client)
    {
        await AgentLock.WaitAsync();
        try
        {
            if (_agentId is null)
            {
                var configured = Environment.GetEnvironmentVariable("NEXAVOXA_E2E_AGENT_ID");
                if (!string.IsNullOrEmpty(configured))
                {
                    _agentId = long.Parse(configured, System.Globalization.CultureInfo.InvariantCulture);
                }
                else
                {
                    var first = await client.Agents.ListAsync(new AgentListParams { Limit = 1 });
                    Assert.True(first.Data.Count > 0, "The sandbox account has no agent.");
                    _agentId = first.Data[0].Id;
                }
            }

            return _agentId.Value;
        }
        finally
        {
            AgentLock.Release();
        }
    }
}
