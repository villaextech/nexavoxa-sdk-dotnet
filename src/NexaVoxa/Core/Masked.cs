using System;

namespace NexaVoxa.Core;

/// <summary>
/// What a response object's <c>ToString()</c> shows of a secret, so printing or logging an
/// object never leaks one. The property itself always holds the whole value.
/// </summary>
internal static class Masked
{
    // Prefixes that say what a value is and are not secret, longest first. Only these are shown:
    // the random part of a token can hold "_" too, so any other text is hidden whole.
    private static readonly string[] KnownPrefixes = { "whsec_", "pk_live_", "pk_test_", "pk_" };

    /// <summary>
    /// The value's known prefix (<c>whsec_...</c>, <c>pk_...</c>), or <c>***</c>; never any of
    /// its secret characters.
    /// </summary>
    public static string? Secret(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        foreach (var prefix in KnownPrefixes)
        {
            if (value!.Length > prefix.Length && value.StartsWith(prefix, StringComparison.Ordinal))
            {
                return prefix + "...";
            }
        }

        return "***";
    }

    /// <summary>
    /// A link with its query (where a signed link keeps its signature) and fragment replaced by
    /// <c>...</c>.
    /// </summary>
    public static string? Link(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return value;
        }

        var query = value!.IndexOf('?');
        var fragment = value.IndexOf('#');
        var end = query < 0 ? fragment : fragment < 0 ? query : Math.Min(query, fragment);
        return end < 0 ? value : value.Substring(0, end) + value[end] + "...";
    }
}
