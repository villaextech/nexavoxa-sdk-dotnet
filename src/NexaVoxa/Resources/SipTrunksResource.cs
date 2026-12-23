using System;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>
/// Outbound SIP trunks: the lines your agents call out on. Pass a trunk's id as
/// <see cref="CallCreateParams.FromTrunkId"/> or <see cref="CampaignCreateParams.FromTrunkId"/>; without one, calls use the first
/// trunk.
/// </summary>
public sealed class SipTrunksResource
{
    private readonly NexaVoxaClient _client;

    internal SipTrunksResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>Your outbound SIP trunks.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The trunks.</returns>
    public Task<SipTrunkList> ListAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("sip_trunks.list"),
            NexaVoxaJsonContext.Default.SipTrunkList,
            options,
            cancellationToken);

    /// <summary>
    /// Connects a trunk at your SIP provider so agents can call out on it. Needs outbound calling
    /// on your account.
    /// </summary>
    /// <remarks>
    /// Nothing is dialled to check it: a wrong address or password shows up as a failed call. This
    /// is real with a sandbox key too.
    /// </remarks>
    /// <param name="body">The trunk's address, number and credentials.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new trunk (never its password).</returns>
    public Task<SipTrunk> CreateAsync(
        SipTrunkCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("sip_trunks.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.SipTrunk,
            options,
            cancellationToken);

    /// <summary>One of your outbound trunks. Its password is never returned.</summary>
    /// <param name="trunkId">The trunk's id (<c>ST_...</c>).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The trunk.</returns>
    public Task<SipTrunk> GetAsync(
        string trunkId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("sip_trunks.get") { PathParams = new (string, object?)[] { ("trunk_id", trunkId) } },
            NexaVoxaJsonContext.Default.SipTrunk,
            options,
            cancellationToken);

    /// <summary>
    /// Removes a trunk from NexaVoxa; nothing changes at your SIP provider. Refused (a
    /// <see cref="ConflictException"/> with code <c>conflict</c>) while a scheduled, running or
    /// paused campaign calls from it: cancel that campaign first. This is real with a sandbox key
    /// too.
    /// </summary>
    /// <param name="trunkId">The trunk's id (<c>ST_...</c>).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        string trunkId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("sip_trunks.delete") { PathParams = new (string, object?)[] { ("trunk_id", trunkId) } },
            options,
            cancellationToken);
}
