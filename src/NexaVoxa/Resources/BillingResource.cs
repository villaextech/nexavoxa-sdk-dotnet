using System;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Your balance, usage and top-ups.</summary>
public sealed class BillingResource
{
    private readonly NexaVoxaClient _client;

    internal BillingResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>Your balance, and the automatic top-up setting.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The balance.</returns>
    public Task<Balance> GetBalanceAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("billing.balance"),
            NexaVoxaJsonContext.Default.Balance,
            options,
            cancellationToken);

    /// <summary>What you used and what it cost, by day or by agent.</summary>
    /// <param name="query">The days, and how to group them (the last 30 days by day when null).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The usage.</returns>
    public Task<Usage> GetUsageAsync(
        UsageParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("billing.usage") { Query = query?.Query() },
            NexaVoxaJsonContext.Default.Usage,
            options,
            cancellationToken);

    /// <summary>A payment link that adds credit to your balance when paid.</summary>
    /// <param name="body">How much to add.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The link.</returns>
    public Task<TopUpLink> CreateTopUpLinkAsync(
        TopUpLinkCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("billing.create_top_up_link") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.TopUpLink,
            options,
            cancellationToken);
}
