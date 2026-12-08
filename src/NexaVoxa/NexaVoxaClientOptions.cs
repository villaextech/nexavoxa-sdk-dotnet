using System;
using System.Collections.Generic;

namespace NexaVoxa;

/// <summary>How a <see cref="NexaVoxaClient"/> is set up. Everything is optional.</summary>
public sealed class NexaVoxaClientOptions
{
    /// <summary>
    /// The API key (<c>nxa_...</c>, or <c>nxa_test_...</c> for the free sandbox). When null,
    /// the <c>NEXAVOXA_API_KEY</c> environment variable is read. Make one in Dashboard &gt;
    /// Developers.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    /// The API's address. When null, the <c>NEXAVOXA_BASE_URL</c> environment variable is read,
    /// then <c>https://api.nexavoxa.com</c>. It must be https (http only for localhost), with no
    /// user name or password in it.
    /// </summary>
    public string? BaseUrl { get; set; }

    /// <summary>
    /// How long each attempt may take, from sending to the end of the answer (default 60
    /// seconds). <see cref="System.Threading.Timeout.InfiniteTimeSpan"/> means no timeout.
    /// </summary>
    public TimeSpan? Timeout { get; set; }

    /// <summary>How many times a failed request is retried (default 2); 0 for none.</summary>
    public int? MaxRetries { get; set; }

    /// <summary>Headers sent with every request, after the library's own.</summary>
    public IReadOnlyDictionary<string, string>? DefaultHeaders { get; set; }
}
