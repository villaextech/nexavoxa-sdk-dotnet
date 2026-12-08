using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Call campaigns: one agent calling a list of contacts.</summary>
public sealed class CampaignsResource
{
    private readonly NexaVoxaClient _client;

    internal CampaignsResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// Creates a campaign: a draft unless <see cref="CampaignCreateParams.Start"/> is true (then it
    /// starts, or is scheduled for <see cref="CampaignCreateParams.ScheduledAt"/>). The agent must
    /// have <c>max_duration_secs</c> set.
    /// </summary>
    /// <param name="body">The campaign: its name, agent and 1 to 10,000 contacts.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new campaign.</returns>
    public Task<Campaign> CreateAsync(
        CampaignCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("campaigns.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.Campaign,
            options,
            cancellationToken);

    /// <summary>One page of your campaigns, newest first. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="query">The page size and cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Campaign>> ListAsync(
        CampaignListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("campaigns.list"), query, NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>Every campaign, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The campaigns.</returns>
    public IAsyncEnumerable<Campaign> ListAutoPagingAsync(
        CampaignListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("campaigns.list"), query, NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>A campaign, with its progress.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The campaign.</returns>
    public Task<Campaign> GetAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(Request("campaigns.get", campaignId), NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>Deletes a campaign that is not running.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(Request("campaigns.delete", campaignId), options, cancellationToken);

    /// <summary>Starts a draft campaign (or schedules it, when it has a <c>scheduled_at</c>).</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The campaign as it is now.</returns>
    public Task<Campaign> StartAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(Request("campaigns.start", campaignId), NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>Pauses a running campaign: calls in progress finish, no new ones start.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The campaign as it is now.</returns>
    public Task<Campaign> PauseAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(Request("campaigns.pause", campaignId), NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>Resumes a paused campaign.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The campaign as it is now.</returns>
    public Task<Campaign> ResumeAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(Request("campaigns.resume", campaignId), NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>Cancels a campaign for good: contacts not yet called are not called.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The campaign as it is now.</returns>
    public Task<Campaign> CancelAsync(
        long campaignId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(Request("campaigns.cancel", campaignId), NexaVoxaJsonContext.Default.Campaign, options, cancellationToken);

    /// <summary>One page of a campaign's results: one per contact. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="query">The page size and cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<CampaignResult>> ListResultsAsync(
        long campaignId,
        CampaignResultListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(Request("campaigns.results", campaignId), query, NexaVoxaJsonContext.Default.CampaignResult, options, cancellationToken);

    /// <summary>Every result of a campaign, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="campaignId">The campaign's id.</param>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The results.</returns>
    public IAsyncEnumerable<CampaignResult> ListResultsAutoPagingAsync(
        long campaignId,
        CampaignResultListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(Request("campaigns.results", campaignId), query, NexaVoxaJsonContext.Default.CampaignResult, options, cancellationToken);

    private static ApiRequest Request(string operation, long campaignId) =>
        new(operation) { PathParams = new (string, object?)[] { ("campaign_id", campaignId) } };
}
