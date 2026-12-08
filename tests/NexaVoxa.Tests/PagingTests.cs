using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

public class PagingTests
{
    private static string Agents(bool hasMore, params long[] ids) =>
        "{\"object\":\"list\",\"data\":[" + string.Join(",", ids.Select(id => "{\"id\":" + id + "}")) + "],\"has_more\":"
        + (hasMore ? "true" : "false") + "}";

    [Fact]
    public async Task Iterating_a_page_walks_every_page_with_the_same_filters()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"data\":[{\"id\":\"call_1\"},{\"id\":\"call_2\"}],\"has_more\":true}")
            .Json(200, "{\"data\":[{\"id\":\"call_3\"}],\"has_more\":false}");

        var page = await t.Client.Calls.ListAsync(new CallListParams { Limit = 2, Status = CallStatus.Completed });
        Assert.Equal(new[] { "call_1", "call_2" }, page.Data.Select(c => c.Id));
        Assert.True(page.HasMore);
        Assert.True(page.HasNextPage);
        Assert.Equal("call_2", page.NextStartingAfter);
        Assert.Single(t.Requests); // nothing more until the loop needs it

        var all = new List<string>();
        await foreach (var call in page)
        {
            all.Add(call.Id);
        }

        Assert.Equal(new[] { "call_1", "call_2", "call_3" }, all);
        Assert.Equal("/v1/calls?limit=2&status=completed", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/calls?limit=2&status=completed&starting_after=call_2", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Pages_one_at_a_time()
    {
        using var t = new TestClient();
        t.Handler.Json(200, Agents(true, 9, 8)).Json(200, Agents(false, 7));
        var first = await t.Client.Agents.ListAsync(new AgentListParams { StartingAfter = 10 });
        var second = await first.GetNextPageAsync();
        Assert.Equal(7, Assert.Single(second.Data).Id);
        Assert.False(second.HasNextPage);
        Assert.Null(second.NextStartingAfter);
        Assert.Equal("/v1/agents?starting_after=10", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/agents?starting_after=8", t.Requests[1].PathAndQuery);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => second.GetNextPageAsync());
        Assert.Equal("This is the last page: check HasNextPage first.", error.Message);
        Assert.Equal(JsonValueKindObject, second.Raw.ValueKind);
    }

    private static System.Text.Json.JsonValueKind JsonValueKindObject => System.Text.Json.JsonValueKind.Object;

    [Fact]
    public async Task An_empty_page_ends_the_list_even_with_has_more()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"data\":[],\"has_more\":true}");
        var page = await t.Client.Agents.ListAsync();
        Assert.True(page.HasMore);
        Assert.False(page.HasNextPage);
        var count = 0;
        await foreach (var _ in page)
        {
            count++;
        }

        Assert.Equal(0, count);
        Assert.Single(t.Requests);
    }

    [Theory]
    [InlineData("{\"data\":[{\"id\":1}]}")]
    [InlineData("{\"data\":[{\"id\":1}],\"has_more\":\"true\"}")]
    [InlineData("{\"data\":[{\"id\":1}],\"has_more\":1}")]
    [InlineData("{\"data\":[{\"id\":1}],\"has_more\":null}")]
    public async Task Only_has_more_true_means_more(string json)
    {
        using var t = new TestClient();
        t.Handler.Json(200, json);
        var page = await t.Client.Agents.ListAsync();
        Assert.False(page.HasMore);
        Assert.False(page.HasNextPage);
    }

    [Fact]
    public async Task Null_data_is_an_empty_page_and_other_shapes_are_refused()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"data\":null,\"has_more\":false}")
            .Json(200, "{\"data\":{\"id\":1}}")
            .Json(200, "[]")
            .Json(200, "{\"data\":[{\"id\":\"x\"}]}")
            .Json(200, "{\"data\":[null]}");
        Assert.Empty((await t.Client.Agents.ListAsync()).Data);
        Assert.Equal(
            "Expected a list object with a data array.",
            (await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.ListAsync())).ApiMessage);
        Assert.Equal(
            "Expected a list object.",
            (await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.ListAsync())).ApiMessage);
        Assert.StartsWith(
            "The answer to GET /v1/agents does not match a list of Agent ($.id: ",
            (await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.ListAsync())).ApiMessage,
            StringComparison.Ordinal);
        Assert.Contains(
            "Expected an object, got null.",
            (await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.ListAsync())).ApiMessage,
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_page_that_repeats_its_cursor_stops_the_loop()
    {
        using var t = new TestClient();
        t.Handler.Json(200, Agents(true, 1, 2)).Json(200, Agents(true, 1, 2));
        var page = await t.Client.Agents.ListAsync();
        var error = await Assert.ThrowsAsync<NexaVoxaException>(async () =>
        {
            await foreach (var _ in page)
            {
            }
        });
        Assert.Equal("The API returned the page after '2' twice; stopping.", error.Message);
        Assert.Equal(2, t.Requests.Count);
    }

    [Fact]
    public async Task Campaign_results_page_by_number()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"data\":[{\"to\":\"+14155550100\"}],\"has_more\":true}")
            .Json(200, "{\"data\":[{\"to\":\"+14155550101\"}],\"has_more\":false}");
        var rows = new List<string>();
        await foreach (var row in t.Client.Campaigns.ListResultsAutoPagingAsync(5, new CampaignResultListParams { Limit = 1 }))
        {
            rows.Add(row.To);
        }

        Assert.Equal(new[] { "+14155550100", "+14155550101" }, rows);
        Assert.Equal("/v1/campaigns/5/results?limit=1&starting_after=%2B14155550100", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Auto_paging_checks_ids_now_and_fetches_only_when_enumerated()
    {
        using var t = new TestClient();
        Assert.Throws<ArgumentException>(() => t.Client.KnowledgeBases.Documents.ListAutoPagingAsync(" "));
        Assert.Throws<ArgumentException>(() => { _ = t.Client.Webhooks.ListDeliveriesAsync(".."); });

        var lazy = t.Client.Webhooks.ListDeliveriesAutoPagingAsync("whep_1", new WebhookDeliveryListParams { Status = WebhookDeliveryStatus.Failed });
        Assert.Empty(t.Requests);

        t.Handler.Json(200, "{\"data\":[{\"id\":\"whd_1\"},{\"id\":\"whd_2\"}],\"has_more\":true}")
            .Json(200, "{\"data\":[{\"id\":\"whd_3\"}],\"has_more\":false}");
        var ids = new List<string>();
        await foreach (var delivery in lazy)
        {
            ids.Add(delivery.Id);
        }

        Assert.Equal(new[] { "whd_1", "whd_2", "whd_3" }, ids);
        Assert.Equal("/v1/webhook-endpoints/whep_1/deliveries?status=failed", t.Requests[0].PathAndQuery);
        Assert.Equal("/v1/webhook-endpoints/whep_1/deliveries?status=failed&starting_after=whd_2", t.Requests[1].PathAndQuery);
    }

    [Fact]
    public async Task Breaking_out_of_the_loop_fetches_no_more()
    {
        using var t = new TestClient();
        t.Handler.Json(200, Agents(true, 1, 2));
        await foreach (var agent in t.Client.Agents.ListAutoPagingAsync())
        {
            if (agent.Id == 2)
            {
                break;
            }
        }

        Assert.Single(t.Requests);
    }

    [Fact]
    public async Task Cancelling_the_loop_cancels_the_next_fetch()
    {
        using var t = new TestClient();
        using var cts = new CancellationTokenSource();
        t.Handler.Json(200, Agents(true, 1)).Hang();
        var seen = 0;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
        {
            await foreach (var _ in t.Client.Agents.ListAutoPagingAsync().WithCancellation(cts.Token))
            {
                seen++;
                cts.CancelAfter(20);
            }
        });
        Assert.Equal(1, seen);
        Assert.Equal(2, t.Requests.Count);
    }

    [Fact]
    public async Task Pages_are_requested_with_the_request_options()
    {
        using var t = new TestClient();
        t.Handler.Json(200, Agents(true, 1)).Json(200, Agents(false, 2));
        var options = new RequestOptions { ExtraHeaders = new Dictionary<string, string> { ["X-Trace"] = "t1" } };
        var ids = new List<long>();
        await foreach (var agent in t.Client.Agents.ListAutoPagingAsync(null, options))
        {
            ids.Add(agent.Id);
        }

        Assert.Equal(new long[] { 1, 2 }, ids);
        Assert.All(t.Requests, r => Assert.Equal("t1", r.Header("X-Trace")));
        Assert.Equal(new[] { "/v1/agents", "/v1/agents?starting_after=1" }, t.Requests.Select(r => r.PathAndQuery));
    }
}
