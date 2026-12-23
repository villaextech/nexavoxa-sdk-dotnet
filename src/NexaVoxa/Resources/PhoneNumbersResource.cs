using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Phone numbers: your own, bought ones, their inbound config webhook, and texts back.</summary>
public sealed class PhoneNumbersResource
{
    private readonly NexaVoxaClient _client;

    internal PhoneNumbersResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>Your phone numbers.</summary>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The numbers.</returns>
    public Task<PhoneNumberList> ListAsync(
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.list"),
            NexaVoxaJsonContext.Default.PhoneNumberList,
            options,
            cancellationToken);

    /// <summary>Adds a number you already have (bring your own, over SIP).</summary>
    /// <param name="body">The number and its SIP details.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number.</returns>
    public Task<PhoneNumber> RegisterAsync(
        PhoneNumberRegisterParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.register") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>Numbers you can buy.</summary>
    /// <param name="query">The country, area code and digits to look for.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The numbers.</returns>
    public Task<AvailablePhoneNumberList> SearchAvailableAsync(
        AvailableNumberSearchParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.search_available") { Query = query?.Query() },
            NexaVoxaJsonContext.Default.AvailablePhoneNumberList,
            options,
            cancellationToken);

    /// <summary>Buys a number (from <see cref="SearchAvailableAsync"/>). It is charged.</summary>
    /// <param name="body">The number, and the agent that answers it.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number bought.</returns>
    public Task<PurchasedPhoneNumber> PurchaseAsync(
        PhoneNumberPurchaseParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.purchase") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.PurchasedPhoneNumber,
            options,
            cancellationToken);

    /// <summary>Gives a number to an agent: it answers the number's calls.</summary>
    /// <param name="numberId">The number's id.</param>
    /// <param name="body">The agent.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number as it is now.</returns>
    public Task<PhoneNumber> AssignAsync(
        string numberId,
        PhoneNumberAssignParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.assign")
            {
                PathParams = new (string, object?)[] { ("number_id", numberId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>Whether texts to these numbers (E.164, at most 10) come back to your inbox.</summary>
    /// <param name="numbers">The numbers.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Each number's status.</returns>
    public Task<ReplyStatus> GetReplyStatusAsync(
        IEnumerable<string> numbers,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        GetReplyStatusAsync(
            string.Join(",", numbers ?? throw new ArgumentNullException(nameof(numbers))),
            options,
            cancellationToken);

    /// <summary>Whether texts to these numbers come back to your inbox.</summary>
    /// <param name="numbers">The numbers, comma-separated (E.164, at most 10).</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>Each number's status.</returns>
    public Task<ReplyStatus> GetReplyStatusAsync(
        string numbers,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.reply_status")
            {
                Query = new[]
                {
                    new KeyValuePair<string, object?>("numbers", numbers ?? throw new ArgumentNullException(nameof(numbers))),
                },
            },
            NexaVoxaJsonContext.Default.ReplyStatus,
            options,
            cancellationToken);

    /// <summary>
    /// One of your inbound numbers: the agent its calls reach, the <c>sip_uri</c> your carrier
    /// sends calls to, and its inbound config webhook with the last failure, if any.
    /// </summary>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number.</returns>
    public Task<PhoneNumber> GetAsync(
        string numberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.get") { PathParams = new (string, object?)[] { ("number_id", numberId) } },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>
    /// Renames a number or sets its inbound config webhook. Only the fields you set change.
    /// </summary>
    /// <remarks>
    /// With <see cref="PhoneNumberUpdateParams.InboundConfigUrl"/> set, each inbound call first
    /// asks your server which agent answers and with what variables; your server has 3 seconds,
    /// and if it fails the agent the number is routed to answers as usual. The number still has to
    /// be routed to an agent (<see cref="AssignAsync"/>). The answer's
    /// <see cref="PhoneNumber.InboundConfigSecret"/> signs those requests.
    /// </remarks>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="body">The changes.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number as it is now.</returns>
    public Task<PhoneNumber> UpdateAsync(
        string numberId,
        PhoneNumberUpdateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.update")
            {
                PathParams = new (string, object?)[] { ("number_id", numberId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>
    /// Removes a number from NexaVoxa: its route, its trunk and its settings. Calls to it are no
    /// longer answered.
    /// </summary>
    /// <remarks>
    /// It does not cancel the number with your carrier. A number on your Twilio account, including
    /// one bought with <see cref="PurchaseAsync"/>, stays yours and Twilio keeps billing you for it
    /// until you release it there. To use it here again, <see cref="RegisterAsync"/> it. This is
    /// real with a sandbox key too.
    /// </remarks>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        string numberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("phone_numbers.delete") { PathParams = new (string, object?)[] { ("number_id", numberId) } },
            options,
            cancellationToken);

    /// <summary>
    /// Stops routing a number to its agent: its inbound calls are no longer answered. The number
    /// stays on your account, with its name and settings; route it again with
    /// <see cref="AssignAsync"/>. Fine on a number that is not routed.
    /// </summary>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number as it is now.</returns>
    public Task<PhoneNumber> UnassignAsync(
        string numberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.unassign") { PathParams = new (string, object?)[] { ("number_id", numberId) } },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>
    /// Replaces the secret that signs a number's inbound config requests. The answer's
    /// <see cref="PhoneNumber.InboundConfigSecret"/> is the new one, shown only this once; the old
    /// one stops working at once.
    /// </summary>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The number, with its new secret.</returns>
    public Task<PhoneNumber> RotateInboundConfigSecretAsync(
        string numberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.rotate_inbound_config_secret")
            {
                PathParams = new (string, object?)[] { ("number_id", numberId) },
            },
            NexaVoxaJsonContext.Default.PhoneNumber,
            options,
            cancellationToken);

    /// <summary>
    /// Sends the number's inbound config webhook a signed sample call (<c>data.test</c> is true)
    /// and returns what would have been done with the answer: the agent that would answer, its
    /// variables and overrides, or why the number's own agent would answer instead.
    /// </summary>
    /// <remarks>
    /// No call is placed and nothing is charged. The request to your server is real with a
    /// sandbox key too.
    /// </remarks>
    /// <param name="numberId">The number's id (a trunk id, <c>ST_...</c>), or the number itself in E.164.</param>
    /// <param name="body">The caller's number to put in the sample; null for an example number.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>What your webhook answered, and what it would do.</returns>
    public Task<InboundConfigTestResult> TestInboundConfigAsync(
        string numberId,
        InboundConfigTestParams? body = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.test_inbound_config")
            {
                PathParams = new (string, object?)[] { ("number_id", numberId) },
                Body = ApiRequest.Fields(body),
            },
            NexaVoxaJsonContext.Default.InboundConfigTestResult,
            options,
            cancellationToken);

    /// <summary>Makes texts to a number come back to your inbox.</summary>
    /// <param name="numberId">The number's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The result.</returns>
    public Task<EnableRepliesResult> EnableRepliesAsync(
        string numberId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("phone_numbers.enable_replies") { PathParams = new (string, object?)[] { ("number_id", numberId) } },
            NexaVoxaJsonContext.Default.EnableRepliesResult,
            options,
            cancellationToken);
}
