using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Phone numbers: your own, bought ones, and texts back.</summary>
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
