using System;

namespace NexaVoxa.Core;

/// <summary>Argument checks that compile on every target.</summary>
internal static class Guard
{
    public static T NotNull<T>(T? value, string name)
        where T : class
    {
#if NET6_0_OR_GREATER
        ArgumentNullException.ThrowIfNull(value, name);
        return value;
#else
        return value ?? throw new ArgumentNullException(name);
#endif
    }
}
