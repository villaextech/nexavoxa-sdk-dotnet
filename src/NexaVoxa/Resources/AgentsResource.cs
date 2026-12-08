using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Voice agents: create, configure and delete them, and their publishable keys.</summary>
public sealed class AgentsResource
{
    private readonly NexaVoxaClient _client;

    internal AgentsResource(NexaVoxaClient client)
    {
        _client = client;
        WebKeys = new AgentWebKeysResource(client);
    }

    /// <summary>An agent's publishable keys (<c>pk_...</c>), for browser calls from your website.</summary>
    public AgentWebKeysResource WebKeys { get; }

    /// <summary>
    /// Creates an agent: from a template (<see cref="AgentCreateParams.TemplateId"/>), from a
    /// one-sentence <see cref="AgentCreateParams.Description"/>, or from the settings you give.
    /// </summary>
    /// <param name="body">The agent's settings; all optional.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new agent.</returns>
    public Task<Agent> CreateAsync(
        AgentCreateParams? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.create") { Body = ApiRequest.Fields(body) },
            NexaVoxaJsonContext.Default.Agent,
            options,
            cancellationToken);

    /// <summary>One page of your agents, newest first. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="query">The page size and cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Agent>> ListAsync(
        AgentListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("agents.list"), query, NexaVoxaJsonContext.Default.Agent, options, cancellationToken);

    /// <summary>Every agent, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The agents.</returns>
    public IAsyncEnumerable<Agent> ListAutoPagingAsync(
        AgentListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("agents.list"), query, NexaVoxaJsonContext.Default.Agent, options, cancellationToken);

    /// <summary>The templates an agent can be created from.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The templates.</returns>
    public Task<AgentTemplateList> ListTemplatesAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.templates"),
            NexaVoxaJsonContext.Default.AgentTemplateList,
            options,
            cancellationToken);

    /// <summary>The providers, models and voices an agent can use.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The choices.</returns>
    public Task<AgentOptions> GetOptionsAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.options"),
            NexaVoxaJsonContext.Default.AgentOptions,
            options,
            cancellationToken);

    /// <summary>An agent.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The agent.</returns>
    public Task<Agent> GetAsync(
        long agentId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.get") { PathParams = new (string, object?)[] { ("agent_id", agentId) } },
            NexaVoxaJsonContext.Default.Agent,
            options,
            cancellationToken);

    /// <summary>
    /// Changes an agent. Only the fields you set change; see <see cref="AgentUpdateParams"/> for
    /// how null, groups and lists behave.
    /// </summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="body">The changes.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The agent as it is now.</returns>
    public Task<Agent> UpdateAsync(
        long agentId,
        AgentUpdateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.update")
            {
                PathParams = new (string, object?)[] { ("agent_id", agentId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.Agent,
            options,
            cancellationToken);

    /// <summary>Deletes an agent.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        long agentId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("agents.delete") { PathParams = new (string, object?)[] { ("agent_id", agentId) } },
            options,
            cancellationToken);
}

/// <summary>
/// An agent's publishable keys (<c>pk_...</c>): a web page uses one to start a browser call with
/// the agent, from the websites the key allows.
/// </summary>
public sealed class AgentWebKeysResource
{
    private readonly NexaVoxaClient _client;

    internal AgentWebKeysResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>Creates a publishable key for an agent.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="body">The key's settings; <see cref="WebCallKeyCreateParams.AllowedOrigins"/> is required.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new key.</returns>
    public Task<WebCallKey> CreateAsync(
        long agentId,
        WebCallKeyCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.web_keys.create")
            {
                PathParams = new (string, object?)[] { ("agent_id", agentId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.WebCallKey,
            options,
            cancellationToken);

    /// <summary>An agent's publishable keys.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The keys.</returns>
    public Task<WebCallKeyList> ListAsync(
        long agentId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.web_keys.list") { PathParams = new (string, object?)[] { ("agent_id", agentId) } },
            NexaVoxaJsonContext.Default.WebCallKeyList,
            options,
            cancellationToken);

    /// <summary>Changes a publishable key. Only the fields you set change.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="keyId">The key's id.</param>
    /// <param name="body">The changes.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The key as it is now.</returns>
    public Task<WebCallKey> UpdateAsync(
        long agentId,
        long keyId,
        WebCallKeyUpdateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("agents.web_keys.update")
            {
                PathParams = new (string, object?)[] { ("agent_id", agentId), ("key_id", keyId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.WebCallKey,
            options,
            cancellationToken);

    /// <summary>Deletes a publishable key: web pages using it can no longer start calls.</summary>
    /// <param name="agentId">The agent's id.</param>
    /// <param name="keyId">The key's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        long agentId,
        long keyId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("agents.web_keys.delete")
            {
                PathParams = new (string, object?)[] { ("agent_id", agentId), ("key_id", keyId) },
            },
            options,
            cancellationToken);
}
