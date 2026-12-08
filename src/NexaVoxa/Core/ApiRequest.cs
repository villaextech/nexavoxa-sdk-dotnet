using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NexaVoxa.Models;

namespace NexaVoxa.Core;

/// <summary>What a resource method asks for: an operation and its parts, before the request options.</summary>
internal sealed class ApiRequest
{
    public ApiRequest(string operationName)
    {
        Operation = Operations.Get(operationName);
    }

    public Operation Operation { get; }

    /// <summary>The path parameters by their names in the path template.</summary>
    public (string Name, object? Value)[] PathParams { get; set; } = Array.Empty<(string, object?)>();

    /// <summary>Query parameters; null values are not sent.</summary>
    public IEnumerable<KeyValuePair<string, object?>>? Query { get; set; }

    /// <summary>The fields of a JSON body; null when the request sends none (unless <c>ExtraBody</c> is set).</summary>
    public IEnumerable<KeyValuePair<string, object?>>? Body { get; set; }

    /// <summary>A body already encoded (a file upload), with its content type.</summary>
    public byte[]? Content { get; set; }

    /// <summary>The content type of <see cref="Content"/>.</summary>
    public string? ContentType { get; set; }

    /// <summary>The method's own headers (<c>Origin</c>).</summary>
    public List<KeyValuePair<string, string>>? Headers { get; set; }

    /// <summary>A JSON body of <paramref name="body"/>'s fields, checked for required ones; <c>{}</c> when null.</summary>
    public static IEnumerable<KeyValuePair<string, object?>> Fields(ApiParams? body)
    {
        if (body is null)
        {
            return Array.Empty<KeyValuePair<string, object?>>();
        }

        body.CheckRequired();
        return body.Fields;
    }
}

/// <summary>Everything about one request that stays the same across its retries.</summary>
internal sealed class PreparedRequest
{
    public PreparedRequest(
        Operation operation,
        string path,
        string pathAndQuery,
        byte[]? content,
        string? contentType,
        List<KeyValuePair<string, string>> headers,
        TimeSpan? timeout,
        int? maxRetries)
    {
        Operation = operation;
        Path = path;
        PathAndQuery = pathAndQuery;
        Content = content;
        ContentType = contentType;
        Headers = headers;
        Timeout = timeout;
        MaxRetries = maxRetries;
    }

    public Operation Operation { get; }

    public string Path { get; }

    public string PathAndQuery { get; }

    public byte[]? Content { get; }

    public string? ContentType { get; }

    public List<KeyValuePair<string, string>> Headers { get; }

    public TimeSpan? Timeout { get; }

    public int? MaxRetries { get; }

    /// <summary>Whether the API keeps this write's answer under an Idempotency-Key.</summary>
    public bool Keyed
    {
        get
        {
            if (!Operation.Auth)
            {
                return false;
            }

            foreach (var header in Headers)
            {
                if (HttpText.IsIdempotencyHeader(header.Key) && header.Value.Trim().Length > 0)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether the API answers a repeat from its record: a key, and at most 1 MiB.</summary>
    public bool Replayable => Keyed && (Content?.Length ?? 0) <= Constants.MaxIdempotentBodyBytes;
}

/// <summary>Turning values into the text of a URL or a header.</summary>
internal static class HttpText
{
    public static bool IsIdempotencyHeader(string name) =>
        string.Equals(name, Constants.IdempotencyHeader, StringComparison.OrdinalIgnoreCase);

    /// <summary>The caller's Idempotency-Key, refused before sending when it can't work.</summary>
    public static string CheckIdempotencyKey(string? key)
    {
        if (key is null || key.Trim().Length == 0)
        {
            throw new ArgumentException("IdempotencyKey must not be blank.", nameof(key));
        }

        if (key.Trim().Length != key.Length)
        {
            // HTTP strips it, so the API would keep another key than the one you keep.
            throw new ArgumentException("IdempotencyKey must not start or end with whitespace.", nameof(key));
        }

        if (key.Length > Constants.MaxIdempotencyKeyLength)
        {
            throw new ArgumentException(
                $"IdempotencyKey must be at most {Constants.MaxIdempotencyKeyLength} characters (got {key.Length}).",
                nameof(key));
        }

        foreach (var ch in key)
        {
            if (ch is < ' ' or > '~')
            {
                throw new ArgumentException(
                    "IdempotencyKey must be printable ASCII (letters, digits, '-' and '_' are safest).",
                    nameof(key));
            }
        }

        return key;
    }

    /// <summary>The path with its parameters filled in, each percent-encoded.</summary>
    public static string Path(Operation operation, (string Name, object? Value)[] parameters)
    {
        var path = operation.Path;
        foreach (var (name, value) in parameters)
        {
            var text = value is null ? string.Empty : Text(value);
            if (text.Trim().Length == 0 || text is "." or "..")
            {
                // An empty id would turn GET /v1/calls/{id} into GET /v1/calls/ (another route).
                // "." and ".." are resolved by the URL itself, encoded or not: DELETE
                // .../documents/.. would be DELETE on the knowledge base.
                throw new ArgumentException($"{name} must not be empty, '.' or '..' (got '{text}').", name);
            }

            path = path.Replace("{" + name + "}", Uri.EscapeDataString(text));
        }

        return path;
    }

    /// <summary>
    /// The query string, without the <c>?</c>. Built by hand so that every reserved character is
    /// percent-encoded: the API reads a <c>+</c> in a query value (an E.164 number) only as %2B.
    /// </summary>
    public static string Query(IEnumerable<KeyValuePair<string, object?>> query)
    {
        var builder = new StringBuilder();
        foreach (var pair in query)
        {
            if (pair.Value is null)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append('&');
            }

            builder.Append(Uri.EscapeDataString(pair.Key)).Append('=').Append(Uri.EscapeDataString(Text(pair.Value)));
        }

        return builder.ToString();
    }

    /// <summary>A value as the text of a URL: invariant culture, booleans as true/false.</summary>
    public static string Text(object value) => value switch
    {
        string text => text,
        bool flag => flag ? "true" : "false",
        DateTimeOffset time => TimeFormat.Format(time),
        DateTime time => TimeFormat.Format(time),
        IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty,
    };

    /// <summary>Sets a value in an ordered list of pairs: replaces the first of the same name, else appends.</summary>
    public static void Put<T>(List<KeyValuePair<string, T>> pairs, string name, T value, StringComparison comparison)
    {
        for (var i = 0; i < pairs.Count; i++)
        {
            if (string.Equals(pairs[i].Key, name, comparison))
            {
                pairs[i] = new KeyValuePair<string, T>(pairs[i].Key, value);
                return;
            }
        }

        pairs.Add(new KeyValuePair<string, T>(name, value));
    }
}
