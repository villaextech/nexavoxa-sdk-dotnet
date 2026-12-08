using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using NexaVoxa.Models;

namespace NexaVoxa.Core;

/// <summary>Reading and writing the JSON the API speaks.</summary>
internal static class Json
{
    // Compact, and non-ASCII text written as UTF-8 rather than \u escapes (the body goes to an
    // API, never into an HTML page).
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        Indented = false,
    };

    private static readonly JsonDocumentOptions DocumentOptions = new()
    {
        MaxDepth = 256,
    };

    /// <summary>Parses a body, skipping a UTF-8 byte order mark. False when it is not JSON.</summary>
    public static bool TryParse(byte[] body, out JsonDocument document)
    {
        var start = body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF ? 3 : 0;
        try
        {
            document = JsonDocument.Parse(new ReadOnlyMemory<byte>(body, start, body.Length - start), DocumentOptions);
            return true;
        }
        catch (JsonException)
        {
            document = null!;
            return false;
        }
    }

    /// <summary>A body's text, for messages and <c>RawBody</c>.</summary>
    public static string Text(byte[] body)
    {
        var start = body.Length >= 3 && body[0] == 0xEF && body[1] == 0xBB && body[2] == 0xBF ? 3 : 0;
        return Encoding.UTF8.GetString(body, start, body.Length - start);
    }

    /// <summary>The JSON name of a JSON value's kind, for messages.</summary>
    public static string KindName(JsonValueKind kind) => kind switch
    {
        JsonValueKind.Array => "array",
        JsonValueKind.String => "string",
        JsonValueKind.Number => "number",
        JsonValueKind.True or JsonValueKind.False => "boolean",
        JsonValueKind.Null => "null",
        _ => "object",
    };

    /// <summary>
    /// A JSON object of <paramref name="fields"/>, in order, serialised once: every retry sends the
    /// same bytes, which the API's Idempotency-Key check compares.
    /// </summary>
    public static byte[] EncodeObject(IEnumerable<KeyValuePair<string, object?>> fields)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriterOptions))
        {
            writer.WriteStartObject();
            foreach (var field in fields)
            {
                writer.WritePropertyName(field.Key);
                WriteValue(writer, field.Value);
            }

            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>
    /// Writes a value a caller handed over (a field of a request, <c>ExtraBody</c>, a dictionary of
    /// variables). Only JSON's own kinds are accepted: anything else is refused before sending.
    /// </summary>
    public static void WriteValue(Utf8JsonWriter writer, object? value)
    {
        switch (value)
        {
            case null:
                writer.WriteNullValue();
                break;
            case string text:
                writer.WriteStringValue(text);
                break;
            case bool flag:
                writer.WriteBooleanValue(flag);
                break;
            case int number:
                writer.WriteNumberValue(number);
                break;
            case long number:
                writer.WriteNumberValue(number);
                break;
            case short number:
                writer.WriteNumberValue(number);
                break;
            case byte number:
                writer.WriteNumberValue(number);
                break;
            case sbyte number:
                writer.WriteNumberValue(number);
                break;
            case ushort number:
                writer.WriteNumberValue(number);
                break;
            case uint number:
                writer.WriteNumberValue(number);
                break;
            case ulong number:
                writer.WriteNumberValue(number);
                break;
            case double number:
                CheckFinite(number);
                WriteDouble(writer, number);
                break;
            case float number:
                CheckFinite(number);
                WriteFloat(writer, number);
                break;
            case decimal number:
                writer.WriteNumberValue(number);
                break;
            case DateTimeOffset time:
                writer.WriteStringValue(TimeFormat.Format(time));
                break;
            case DateTime time:
                writer.WriteStringValue(TimeFormat.Format(time));
                break;
            case Guid id:
                writer.WriteStringValue(id);
                break;
            case ApiParams nested:
                WriteObject(writer, nested.Fields);
                break;
            case JsonElement element:
                element.WriteTo(writer);
                break;
            case JsonNode node:
                node.WriteTo(writer);
                break;
            case IEnumerable<KeyValuePair<string, object?>> pairs:
                WriteObject(writer, pairs);
                break;
            case IEnumerable<KeyValuePair<string, string>> pairs:
                writer.WriteStartObject();
                foreach (var pair in pairs)
                {
                    writer.WritePropertyName(pair.Key);
                    writer.WriteStringValue(pair.Value);
                }

                writer.WriteEndObject();
                break;
            case IDictionary dictionary:
                writer.WriteStartObject();
                foreach (DictionaryEntry entry in dictionary)
                {
                    writer.WritePropertyName(Convert.ToString(entry.Key, CultureInfo.InvariantCulture) ?? string.Empty);
                    WriteValue(writer, entry.Value);
                }

                writer.WriteEndObject();
                break;
            case IEnumerable items:
                writer.WriteStartArray();
                foreach (var item in items)
                {
                    WriteValue(writer, item);
                }

                writer.WriteEndArray();
                break;
            default:
                throw new ArgumentException(
                    $"Can't send a {value.GetType().Name} as JSON: use strings, numbers, booleans, "
                    + "dates, lists, dictionaries, JsonElement or JsonNode.");
        }
    }

    private static void WriteObject(Utf8JsonWriter writer, IEnumerable<KeyValuePair<string, object?>> fields)
    {
        writer.WriteStartObject();
        foreach (var field in fields)
        {
            writer.WritePropertyName(field.Key);
            WriteValue(writer, field.Value);
        }

        writer.WriteEndObject();
    }

#if NETSTANDARD2_0
    // System.Text.Json on .NET Framework writes a double with "G17", so 1.1 goes out as
    // 1.1000000000000001. Write the shortest text that reads back as the same number, as it does
    // on .NET Core (and as Python and JavaScript do).
    private static void WriteDouble(Utf8JsonWriter writer, double number)
    {
        var text = number.ToString("R", CultureInfo.InvariantCulture);
        if (double.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture) != number)
        {
            text = number.ToString("G17", CultureInfo.InvariantCulture);
        }

        writer.WriteRawValue(text);
    }

    private static void WriteFloat(Utf8JsonWriter writer, float number)
    {
        var text = number.ToString("R", CultureInfo.InvariantCulture);
        if (float.Parse(text, NumberStyles.Float, CultureInfo.InvariantCulture) != number)
        {
            text = number.ToString("G9", CultureInfo.InvariantCulture);
        }

        writer.WriteRawValue(text);
    }
#else
    private static void WriteDouble(Utf8JsonWriter writer, double number) => writer.WriteNumberValue(number);

    private static void WriteFloat(Utf8JsonWriter writer, float number) => writer.WriteNumberValue(number);
#endif

    private static void CheckFinite(double number)
    {
        if (double.IsNaN(number) || double.IsInfinity(number))
        {
            throw new ArgumentException("Can't send NaN or infinity as JSON.");
        }
    }
}
