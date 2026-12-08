namespace NexaVoxa.Models;

// The values the API uses today for fields with a fixed set of choices. The fields themselves
// are strings, so a value the API adds later is passed through, never an error.

/// <summary>Values of <see cref="Call.Status"/>.</summary>
public static class CallStatus
{
    /// <summary>Placed, not answered yet.</summary>
    public const string Queued = "queued";

    /// <summary>On the line now.</summary>
    public const string InProgress = "in_progress";

    /// <summary>Over.</summary>
    public const string Completed = "completed";

    /// <summary>It did not go through.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="Call.Direction"/>.</summary>
public static class CallDirection
{
    /// <summary>The agent called out.</summary>
    public const string Outbound = "outbound";

    /// <summary>Someone called a number of yours.</summary>
    public const string Inbound = "inbound";

    /// <summary>A browser call.</summary>
    public const string Web = "web";
}

/// <summary>Values of <see cref="CallOutcome.Value"/> and <see cref="CallOutcomeSetParams.Outcome"/>.</summary>
public static class CallOutcomes
{
    /// <summary>Something was booked.</summary>
    public const string Booked = "booked";

    /// <summary>A follow-up is needed.</summary>
    public const string FollowUp = "follow_up";

    /// <summary>Questions were answered.</summary>
    public const string Answered = "answered";

    /// <summary>The call was transferred.</summary>
    public const string Transferred = "transferred";

    /// <summary>The call was not relevant.</summary>
    public const string NotRelevant = "not_relevant";

    /// <summary>Nobody engaged.</summary>
    public const string NoEngagement = "no_engagement";
}

/// <summary>Values of <see cref="KnowledgeBaseDocument.Status"/>.</summary>
public static class DocumentStatus
{
    /// <summary>Waiting to be read.</summary>
    public const string Pending = "pending";

    /// <summary>Being indexed.</summary>
    public const string Indexing = "indexing";

    /// <summary>Agents answer from it.</summary>
    public const string Ready = "ready";

    /// <summary>It failed: see <see cref="KnowledgeBaseDocument.Error"/>.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="WebhookDelivery.Status"/>.</summary>
public static class WebhookDeliveryStatus
{
    /// <summary>Not delivered yet.</summary>
    public const string Pending = "pending";

    /// <summary>Your endpoint answered 2xx.</summary>
    public const string Succeeded = "succeeded";

    /// <summary>Every attempt failed.</summary>
    public const string Failed = "failed";
}

/// <summary>Values of <see cref="AgentGreeting.Mode"/>.</summary>
public static class GreetingMode
{
    /// <summary>The agent speaks first.</summary>
    public const string Enabled = "enabled";

    /// <summary>The agent greets once the caller has spoken.</summary>
    public const string AfterCaller = "after_caller";

    /// <summary>No greeting.</summary>
    public const string Disabled = "disabled";
}

/// <summary>Values of <see cref="AgentPrivacy.Redaction"/>.</summary>
public static class RedactionMode
{
    /// <summary>Nothing is hidden.</summary>
    public const string Off = "off";

    /// <summary>Card details are hidden.</summary>
    public const string Pci = "pci";

    /// <summary>Every personal detail is hidden.</summary>
    public const string Full = "full";
}

/// <summary>Values of <see cref="UsageParams.GroupBy"/>.</summary>
public static class UsageGroupBy
{
    /// <summary>One line per day and component.</summary>
    public const string Day = "day";

    /// <summary>One line per agent.</summary>
    public const string Agent = "agent";
}
