using System;
using System.Collections.Generic;
using System.Globalization;

namespace NexaVoxa.Models;

/// <summary>The base of the query parameters of a request: a property left null is not sent.</summary>
public abstract class QueryParams
{
    private protected QueryParams()
    {
    }

    /// <summary>The query parameters by their API names, in order (null ones are skipped).</summary>
    internal abstract IEnumerable<KeyValuePair<string, object?>> Query();

    private protected static KeyValuePair<string, object?> Pair(string name, object? value) => new(name, value);
}

/// <summary>Paging: how many items per page, and where a page starts.</summary>
public abstract class PageParams : QueryParams
{
    private protected PageParams()
    {
    }

    /// <summary>How many items per page: 1 to 100 (the API's default is 20).</summary>
    public int? Limit { get; set; }

    /// <summary>The cursor to start after, as text; null for the first page.</summary>
    internal abstract string? StartingAfterText { get; }

    /// <summary>The filters, without the cursor: they apply to every page.</summary>
    internal override IEnumerable<KeyValuePair<string, object?>> Query()
    {
        yield return Pair("limit", Limit);
        foreach (var filter in Filters())
        {
            yield return filter;
        }
    }

    /// <summary>A list's own filters.</summary>
    private protected virtual IEnumerable<KeyValuePair<string, object?>> Filters()
    {
        yield break;
    }

    private protected static string? Text(long? value) => value?.ToString(CultureInfo.InvariantCulture);
}

/// <summary>Paging through your agents.</summary>
public sealed class AgentListParams : PageParams
{
    /// <summary>Start after the agent with this id (the library does this for you when it pages).</summary>
    public long? StartingAfter { get; set; }

    internal override string? StartingAfterText => Text(StartingAfter);
}

/// <summary>Filters and paging for your calls. Filters combine, and apply to every page.</summary>
public sealed class CallListParams : PageParams
{
    /// <summary>Start after the call with this id.</summary>
    public string? StartingAfter { get; set; }

    /// <summary>Only this agent's calls.</summary>
    public long? AgentId { get; set; }

    /// <summary><c>outbound</c>, <c>inbound</c> or <c>web</c> (see <see cref="CallDirection"/>).</summary>
    public string? Direction { get; set; }

    /// <summary><c>queued</c>, <c>in_progress</c>, <c>completed</c> or <c>failed</c> (see <see cref="CallStatus"/>).</summary>
    public string? Status { get; set; }

    /// <summary>
    /// <c>booked</c>, <c>follow_up</c>, <c>answered</c>, <c>transferred</c>, <c>not_relevant</c> or
    /// <c>no_engagement</c> (see <see cref="CallOutcomes"/>).
    /// </summary>
    public string? Outcome { get; set; }

    /// <summary>Only calls placed after this time.</summary>
    public DateTimeOffset? CreatedAfter { get; set; }

    /// <summary>Only calls placed before this time.</summary>
    public DateTimeOffset? CreatedBefore { get; set; }

    /// <summary>Only calls with this number (E.164, e.g. <c>+14155550100</c>).</summary>
    public string? To { get; set; }

    internal override string? StartingAfterText => StartingAfter;

    private protected override IEnumerable<KeyValuePair<string, object?>> Filters()
    {
        yield return Pair("agent_id", AgentId);
        yield return Pair("direction", Direction);
        yield return Pair("status", Status);
        yield return Pair("outcome", Outcome);
        yield return Pair("created_after", CreatedAfter);
        yield return Pair("created_before", CreatedBefore);
        yield return Pair("to", To);
    }
}

/// <summary>Paging through your campaigns.</summary>
public sealed class CampaignListParams : PageParams
{
    /// <summary>Start after the campaign with this id.</summary>
    public long? StartingAfter { get; set; }

    internal override string? StartingAfterText => Text(StartingAfter);
}

/// <summary>Paging through a campaign's results.</summary>
public sealed class CampaignResultListParams : PageParams
{
    /// <summary>Start after the contact with this number (the library does this for you).</summary>
    public string? StartingAfter { get; set; }

    internal override string? StartingAfterText => StartingAfter;
}

/// <summary>Paging through your knowledge bases.</summary>
public sealed class KnowledgeBaseListParams : PageParams
{
    /// <summary>Start after the knowledge base with this id.</summary>
    public string? StartingAfter { get; set; }

    internal override string? StartingAfterText => StartingAfter;
}

/// <summary>Paging through a knowledge base's documents.</summary>
public sealed class DocumentListParams : PageParams
{
    /// <summary>Start after the document with this id.</summary>
    public string? StartingAfter { get; set; }

    internal override string? StartingAfterText => StartingAfter;
}

/// <summary>Filters and paging for a webhook endpoint's deliveries.</summary>
public sealed class WebhookDeliveryListParams : PageParams
{
    /// <summary>Start after the delivery with this id.</summary>
    public string? StartingAfter { get; set; }

    /// <summary><c>pending</c>, <c>succeeded</c> or <c>failed</c> (see <see cref="WebhookDeliveryStatus"/>).</summary>
    public string? Status { get; set; }

    internal override string? StartingAfterText => StartingAfter;

    private protected override IEnumerable<KeyValuePair<string, object?>> Filters()
    {
        yield return Pair("status", Status);
    }
}

/// <summary>Filters and paging for your contacts. Filters combine, and apply to every page.</summary>
public sealed class ContactListParams : PageParams
{
    /// <summary>Start after the contact with this id.</summary>
    public long? StartingAfter { get; set; }

    /// <summary>Part of a name, an email address or a tag, or at least three digits of the number.</summary>
    public string? Search { get; set; }

    /// <summary>Only contacts with this status: <c>new</c>, <c>active</c>, <c>customer</c> or <c>lost</c> (see <see cref="ContactStatus"/>).</summary>
    public string? Status { get; set; }

    /// <summary>Also list website-chat visitors who left neither a number nor an email address (the API's default is false).</summary>
    public bool? IncludeVisitors { get; set; }

    internal override string? StartingAfterText => Text(StartingAfter);

    private protected override IEnumerable<KeyValuePair<string, object?>> Filters()
    {
        yield return Pair("search", Search);
        yield return Pair("status", Status);
        yield return Pair("include_visitors", IncludeVisitors);
    }
}

/// <summary>Filters and paging for your text messages. Filters combine, and apply to every page.</summary>
public sealed class MessageListParams : PageParams
{
    /// <summary>Start after the message with this id.</summary>
    public long? StartingAfter { get; set; }

    /// <summary>Only texts to or from this person (E.164, e.g. <c>+14155550123</c>).</summary>
    public string? Number { get; set; }

    /// <summary><c>inbound</c> (texts you received) or <c>outbound</c> (texts you sent); see <see cref="MessageDirection"/>.</summary>
    public string? Direction { get; set; }

    /// <summary>
    /// Only texts with this status: <c>received</c>, <c>queued</c>, <c>sent</c>,
    /// <c>delivered</c> or <c>failed</c> (see <see cref="MessageStatus"/>).
    /// </summary>
    public string? Status { get; set; }

    /// <summary>Only texts sent or received after this time.</summary>
    public DateTimeOffset? CreatedAfter { get; set; }

    /// <summary>Only texts sent or received before this time.</summary>
    public DateTimeOffset? CreatedBefore { get; set; }

    internal override string? StartingAfterText => Text(StartingAfter);

    private protected override IEnumerable<KeyValuePair<string, object?>> Filters()
    {
        yield return Pair("number", Number);
        yield return Pair("direction", Direction);
        yield return Pair("status", Status);
        yield return Pair("created_after", CreatedAfter);
        yield return Pair("created_before", CreatedBefore);
    }
}

/// <summary>Paging through your conversations.</summary>
public sealed class ConversationListParams : PageParams
{
    /// <summary>
    /// Start after this place in the list: a page's <c>NextStartingAfter</c>, as it was sent (it
    /// is not a conversation's id). The library does this for you when it pages.
    /// </summary>
    public string? StartingAfter { get; set; }

    internal override string? StartingAfterText => StartingAfter;
}

/// <summary>Paging through what is in a conversation.</summary>
public sealed class ConversationItemListParams : PageParams
{
    /// <summary>
    /// Start after this place: the <see cref="ConversationItemList.NextStartingAfter"/> of the
    /// page before, as it was sent.
    /// </summary>
    public string? StartingAfter { get; set; }

    internal override string? StartingAfterText => StartingAfter;
}

/// <summary>Which numbers to look for.</summary>
public sealed class AvailableNumberSearchParams : QueryParams
{
    /// <summary>The country, ISO 3166 alpha-2 (e.g. <c>US</c>).</summary>
    public string? Country { get; set; }

    /// <summary>The area code.</summary>
    public string? AreaCode { get; set; }

    /// <summary>Digits the number contains.</summary>
    public string? Contains { get; set; }

    /// <summary>How many to return.</summary>
    public int? Limit { get; set; }

    internal override IEnumerable<KeyValuePair<string, object?>> Query()
    {
        yield return Pair("country", Country);
        yield return Pair("area_code", AreaCode);
        yield return Pair("contains", Contains);
        yield return Pair("limit", Limit);
    }
}

/// <summary>Which sample event to send.</summary>
public sealed class WebhookTestParams : QueryParams
{
    /// <summary>The event to send (<c>call.ended</c> when null).</summary>
    public string? Event { get; set; }

    internal override IEnumerable<KeyValuePair<string, object?>> Query()
    {
        yield return Pair("event", Event);
    }
}

/// <summary>Which days of usage, and how to group them.</summary>
public sealed class UsageParams : QueryParams
{
    /// <summary>The first UTC day (only the date is sent). Default: 29 days before <see cref="To"/>.</summary>
    public DateTime? From { get; set; }

    /// <summary>The last UTC day (only the date is sent). Default: today.</summary>
    public DateTime? To { get; set; }

    /// <summary><c>day</c> (one line per day and component) or <c>agent</c> (see <see cref="UsageGroupBy"/>).</summary>
    public string? GroupBy { get; set; }

    internal override IEnumerable<KeyValuePair<string, object?>> Query()
    {
        yield return Pair("from", Day(From));
        yield return Pair("to", Day(To));
        yield return Pair("group_by", GroupBy);
    }

    // A format: date value: a DateTime is sent as its date, YYYY-MM-DD.
    private static string? Day(DateTime? value) =>
        value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
