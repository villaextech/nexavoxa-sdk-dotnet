using System;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NexaVoxa.Models;

namespace NexaVoxa.Core;

/// <summary>
/// The compile-time JSON contract of every object the API returns: no reflection, so the
/// library works trimmed and ahead-of-time compiled.
/// </summary>
[JsonSourceGenerationOptions(
    GenerationMode = JsonSourceGenerationMode.Metadata,
    Converters = new[] { typeof(UtcDateTimeOffsetConverter) })]
[JsonSerializable(typeof(Agent))]
[JsonSerializable(typeof(AgentTemplateList))]
[JsonSerializable(typeof(AgentOptions))]
[JsonSerializable(typeof(WebCallKey))]
[JsonSerializable(typeof(WebCallKeyList))]
[JsonSerializable(typeof(Call))]
[JsonSerializable(typeof(CallErasure))]
[JsonSerializable(typeof(CallRecording))]
[JsonSerializable(typeof(WebCall))]
[JsonSerializable(typeof(Campaign))]
[JsonSerializable(typeof(CampaignResult))]
[JsonSerializable(typeof(PhoneNumber))]
[JsonSerializable(typeof(PhoneNumberList))]
[JsonSerializable(typeof(AvailablePhoneNumberList))]
[JsonSerializable(typeof(PurchasedPhoneNumber))]
[JsonSerializable(typeof(ReplyStatus))]
[JsonSerializable(typeof(EnableRepliesResult))]
[JsonSerializable(typeof(KnowledgeBase))]
[JsonSerializable(typeof(KnowledgeBaseDocument))]
[JsonSerializable(typeof(WebhookEndpoint))]
[JsonSerializable(typeof(WebhookEndpointList))]
[JsonSerializable(typeof(WebhookEventTypeList))]
[JsonSerializable(typeof(WebhookDelivery))]
[JsonSerializable(typeof(WebhookTestResult))]
[JsonSerializable(typeof(WebhookEvent))]
[JsonSerializable(typeof(Balance))]
[JsonSerializable(typeof(Usage))]
[JsonSerializable(typeof(TopUpLink))]
internal sealed partial class NexaVoxaJsonContext : JsonSerializerContext
{
}

/// <summary>
/// Reads the API's times. A time with no offset is UTC (the API sends UTC); one that is not a
/// time at all is a <see cref="JsonException"/>, never a silent default.
/// </summary>
internal sealed class UtcDateTimeOffsetConverter : JsonConverter<DateTimeOffset>
{
    private const DateTimeStyles Styles = DateTimeStyles.AssumeUniversal;

    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
        {
            throw new JsonException($"Expected a time as a string, got {reader.TokenType}.");
        }

        var text = reader.GetString();
        if (text is not null
            && DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, Styles, out var value))
        {
            return value;
        }

        throw new JsonException($"'{text}' is not a time.");
    }

    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options) =>
        writer.WriteStringValue(TimeFormat.Format(value));
}

/// <summary>How times are written in requests: ISO 8601, at most microseconds, with the offset.</summary>
internal static class TimeFormat
{
    public static string Format(DateTimeOffset value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFzzz", CultureInfo.InvariantCulture);

    public static string Format(DateTime value) =>
        value.ToString("yyyy-MM-dd'T'HH:mm:ss.FFFFFFK", CultureInfo.InvariantCulture);
}
