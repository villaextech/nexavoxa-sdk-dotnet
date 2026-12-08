using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Webhook endpoints: a signed POST to your URL when a call or campaign changes.</summary>
public sealed class WebhooksResource
{
    private readonly NexaVoxaClient _client;

    internal WebhooksResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// Subscribes a URL (public <c>https://</c>) to events (<c>*</c> for all, now and later). The
    /// answer's <see cref="WebhookEndpoint.Secret"/> (<c>whsec_...</c>) is shown once: store it, it
    /// verifies every delivery (see <see cref="Verify(byte[], string, string, TimeSpan?)"/>).
    /// </summary>
    /// <param name="body">The URL and events.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new endpoint, with its secret.</returns>
    public Task<WebhookEndpoint> CreateAsync(
        WebhookEndpointCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.WebhookEndpoint,
            options,
            cancellationToken);

    /// <summary>Your webhook endpoints.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The endpoints.</returns>
    public Task<WebhookEndpointList> ListAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.list"),
            NexaVoxaJsonContext.Default.WebhookEndpointList,
            options,
            cancellationToken);

    /// <summary>The events an endpoint can subscribe to.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The event types.</returns>
    public Task<WebhookEventTypeList> ListEventTypesAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.list_event_types"),
            NexaVoxaJsonContext.Default.WebhookEventTypeList,
            options,
            cancellationToken);

    /// <summary>Changes an endpoint. Only the fields you set change.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="body">The changes.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The endpoint as it is now.</returns>
    public Task<WebhookEndpoint> UpdateAsync(
        string endpointId,
        WebhookEndpointUpdateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.update")
            {
                PathParams = new (string, object?)[] { ("endpoint_id", endpointId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.WebhookEndpoint,
            options,
            cancellationToken);

    /// <summary>Deletes an endpoint: nothing more is sent to it.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        string endpointId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("webhooks.delete") { PathParams = new (string, object?)[] { ("endpoint_id", endpointId) } },
            options,
            cancellationToken);

    /// <summary>One page of an endpoint's deliveries, newest first. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="query">A status filter, the page size and the cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<WebhookDelivery>> ListDeliveriesAsync(
        string endpointId,
        WebhookDeliveryListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(Deliveries(endpointId), query, NexaVoxaJsonContext.Default.WebhookDelivery, options, cancellationToken);

    /// <summary>Every delivery of an endpoint that matches, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="query">A status filter, the page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The deliveries.</returns>
    public IAsyncEnumerable<WebhookDelivery> ListDeliveriesAutoPagingAsync(
        string endpointId,
        WebhookDeliveryListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(Deliveries(endpointId), query, NexaVoxaJsonContext.Default.WebhookDelivery, options, cancellationToken);

    /// <summary>Sends a delivery again now.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="deliveryId">The delivery's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The delivery as it is now.</returns>
    public Task<WebhookDelivery> RetryDeliveryAsync(
        string endpointId,
        string deliveryId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.retry_delivery")
            {
                PathParams = new (string, object?)[] { ("endpoint_id", endpointId), ("delivery_id", deliveryId) },
            },
            NexaVoxaJsonContext.Default.WebhookDelivery,
            options,
            cancellationToken);

    /// <summary>
    /// Replaces an endpoint's signing secret. The answer's <see cref="WebhookEndpoint.Secret"/> is
    /// the new one, shown once; the old one stops working.
    /// </summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The endpoint, with its new secret.</returns>
    public Task<WebhookEndpoint> RotateSecretAsync(
        string endpointId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.rotate_secret") { PathParams = new (string, object?)[] { ("endpoint_id", endpointId) } },
            NexaVoxaJsonContext.Default.WebhookEndpoint,
            options,
            cancellationToken);

    /// <summary>Sends a sample event to an endpoint now, to check your handler.</summary>
    /// <param name="endpointId">The endpoint's id.</param>
    /// <param name="query">Which event to send (<c>call.ended</c> by default).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>How your endpoint answered.</returns>
    public Task<WebhookTestResult> TestAsync(
        string endpointId,
        WebhookTestParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("webhooks.test")
            {
                PathParams = new (string, object?)[] { ("endpoint_id", endpointId) },
                Query = query?.Query(),
            },
            NexaVoxaJsonContext.Default.WebhookTestResult,
            options,
            cancellationToken);

    /// <summary>
    /// Checks a delivery's <c>X-NexaVoxa-Signature</c> and returns its event. Works offline; the
    /// same as <see cref="NexaVoxaWebhook.Verify(byte[], string, string, TimeSpan?)"/>.
    /// </summary>
    /// <param name="payload">The request body exactly as it arrived.</param>
    /// <param name="signatureHeader">The <c>X-NexaVoxa-Signature</c> header's value.</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">Refuse a delivery signed more than this long from now (default 300 seconds).</param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">The delivery is not a genuine, recent NexaVoxa event.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "An instance method, so that client.Webhooks.Verify works as in the other NexaVoxa libraries.")]
    public WebhookEvent Verify(byte[] payload, string? signatureHeader, string secret, TimeSpan? tolerance = null) =>
        NexaVoxaWebhook.Verify(payload, signatureHeader, secret, tolerance);

    /// <summary>Checks a delivery whose body you have as text, and returns its event.</summary>
    /// <param name="payload">The request body exactly as it arrived.</param>
    /// <param name="signatureHeader">The <c>X-NexaVoxa-Signature</c> header's value.</param>
    /// <param name="secret">The endpoint's signing secret, <c>whsec_...</c>.</param>
    /// <param name="tolerance">Refuse a delivery signed more than this long from now (default 300 seconds).</param>
    /// <returns>The delivery's body.</returns>
    /// <exception cref="WebhookVerificationException">The delivery is not a genuine, recent NexaVoxa event.</exception>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Performance", "CA1822", Justification = "An instance method, so that client.Webhooks.Verify works as in the other NexaVoxa libraries.")]
    public WebhookEvent Verify(string payload, string? signatureHeader, string secret, TimeSpan? tolerance = null) =>
        NexaVoxaWebhook.Verify(payload, signatureHeader, secret, tolerance);

    private static ApiRequest Deliveries(string endpointId) =>
        new("webhooks.list_deliveries") { PathParams = new (string, object?)[] { ("endpoint_id", endpointId) } };
}
