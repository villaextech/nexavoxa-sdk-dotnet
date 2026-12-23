using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Models;

namespace NexaVoxa;

/// <summary>
/// One page of a list. <see cref="Data"/> holds this page's items; <c>await foreach</c> over the
/// page walks every item on every page, fetching the next page only when it is needed and stopping
/// when the API says <c>has_more: false</c>.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <example>
/// <code>
/// var page = await client.Calls.ListAsync(new CallListParams { Status = CallStatus.Completed, Limit = 50 });
/// Console.WriteLine(page.Data.Count);   // the first 50
/// await foreach (var call in page)      // all of them, page by page
/// {
///     Console.WriteLine(call.Id);
/// }
/// </code>
/// </example>
public sealed class Page<T> : IAsyncEnumerable<T>
    where T : NexaVoxaModel
{
    private readonly Func<string, CancellationToken, Task<Page<T>>> _fetchPage;

    internal Page(
        IReadOnlyList<T> data,
        bool hasMore,
        string? nextStartingAfter,
        JsonElement raw,
        ApiResponse response,
        Func<string, CancellationToken, Task<Page<T>>> fetchPage)
    {
        Data = data;
        HasMore = hasMore;
        NextStartingAfter = nextStartingAfter;
        Raw = raw;
        Response = response;
        _fetchPage = fetchPage;
    }

    /// <summary>This page's items.</summary>
    public IReadOnlyList<T> Data { get; }

    /// <summary>Whether the API says more items follow (<c>has_more</c>).</summary>
    public bool HasMore { get; }

    /// <summary>
    /// The <c>starting_after</c> of the next page (the last item's id, its <c>to</c> for campaign
    /// results, or the list's own <c>next_starting_after</c> for conversations and their items),
    /// or null on the last page.
    /// </summary>
    public string? NextStartingAfter { get; }

    /// <summary>Whether there is a next page to fetch.</summary>
    public bool HasNextPage => NextStartingAfter is not null;

    /// <summary>The whole response body as the API sent it.</summary>
    public JsonElement Raw { get; }

    /// <summary>The HTTP response this page came in.</summary>
    public ApiResponse Response { get; }

    /// <summary>Fetches the next page.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The next page.</returns>
    /// <exception cref="InvalidOperationException">This is the last page: check <see cref="HasNextPage"/> first.</exception>
    public Task<Page<T>> GetNextPageAsync(CancellationToken cancellationToken = default)
    {
        var cursor = NextStartingAfter
            ?? throw new InvalidOperationException("This is the last page: check HasNextPage first.");
        return _fetchPage(cursor, cancellationToken);
    }

    /// <summary>This page, then each following page, fetched as the loop reaches it.</summary>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The pages.</returns>
    public async IAsyncEnumerable<Page<T>> IteratePagesAsync(
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var page = this;
        while (true)
        {
            yield return page;
            var cursor = page.NextStartingAfter;
            if (cursor is null)
            {
                yield break;
            }

            page = await page._fetchPage(cursor, cancellationToken).ConfigureAwait(false);

            // A page that would start after the same item again would loop forever.
            if (page.NextStartingAfter is not null && page.NextStartingAfter == cursor)
            {
                throw new NexaVoxaException($"The API returned the page after '{cursor}' twice; stopping.");
            }
        }
    }

    /// <summary>Every item on this page and the pages after it.</summary>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>An enumerator over the items.</returns>
    public async IAsyncEnumerator<T> GetAsyncEnumerator(CancellationToken cancellationToken = default)
    {
        await foreach (var page in IteratePagesAsync(cancellationToken).ConfigureAwait(false))
        {
            foreach (var item in page.Data)
            {
                yield return item;
            }
        }
    }

    /// <inheritdoc />
    public override string ToString() =>
        $"Page<{typeof(T).Name}>(Items: {Data.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)}, "
        + $"HasMore: {(HasMore ? "true" : "false")}, NextStartingAfter: {NextStartingAfter ?? "null"})";
}
