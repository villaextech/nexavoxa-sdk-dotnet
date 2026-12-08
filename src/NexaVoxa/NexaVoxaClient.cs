using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Resources;

namespace NexaVoxa;

/// <summary>
/// The NexaVoxa API client. Make one and reuse it: it is thread-safe and holds a pool of
/// connections.
/// </summary>
/// <example>
/// <code>
/// using var client = new NexaVoxaClient(); // reads NEXAVOXA_API_KEY
/// var call = await client.Calls.CreateAsync(new CallCreateParams { AgentId = 42, To = "+14155550100" });
/// Console.WriteLine(call.Status);
/// </code>
/// </example>
public sealed partial class NexaVoxaClient : IDisposable
{
    private static readonly HashSet<string> LocalHosts = new(StringComparer.OrdinalIgnoreCase)
    {
        "localhost",
        "127.0.0.1",
        "[::1]",
    };

    private readonly string _apiKey;
    private readonly HttpClient _http;
    private readonly bool _ownsHttp;
    private readonly TimeSpan _timeout;
    private readonly int _maxRetries;
    private readonly List<KeyValuePair<string, string>> _defaultHeaders = new();
    private readonly Random _random = new();
    private readonly object _randomLock = new();

    /// <summary>
    /// A client with the API key from the <c>NEXAVOXA_API_KEY</c> environment variable (and the
    /// address from <c>NEXAVOXA_BASE_URL</c>, when set).
    /// </summary>
    /// <exception cref="NexaVoxaException">No API key is set, or the address is not https.</exception>
    public NexaVoxaClient()
        : this(new NexaVoxaClientOptions())
    {
    }

    /// <summary>A client with this API key.</summary>
    /// <param name="apiKey">The API key (<c>nxa_live_...</c>, or <c>nxa_test_...</c> for the free sandbox).</param>
    /// <exception cref="NexaVoxaException">The key is blank, or the address from <c>NEXAVOXA_BASE_URL</c> is not https.</exception>
    public NexaVoxaClient(string apiKey)
        : this(new NexaVoxaClientOptions { ApiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey)) })
    {
    }

    /// <summary>A client set up by <paramref name="options"/>.</summary>
    /// <param name="options">The settings; anything left null takes its default.</param>
    /// <param name="httpClient">
    /// An <see cref="HttpClient"/> to send requests with (for a proxy, or a test handler). The
    /// client sends absolute URLs and keeps its own timeout, so the <see cref="HttpClient"/>'s
    /// <c>BaseAddress</c> is not used and its <c>Timeout</c> should be infinite or longer than the
    /// client's. It is not disposed with the client. When null, the client makes its own.
    /// </param>
    /// <exception cref="NexaVoxaException">No API key is set, or the address is not https.</exception>
    public NexaVoxaClient(NexaVoxaClientOptions options, HttpClient? httpClient = null)
        : this(options, httpClient, Environment.GetEnvironmentVariable)
    {
    }

    /// <summary>The constructor itself, with the environment to read (tests pass their own).</summary>
    internal NexaVoxaClient(NexaVoxaClientOptions options, HttpClient? httpClient, Func<string, string?> environment)
    {
        Guard.NotNull(options, nameof(options));

        var apiKey = options.ApiKey ?? environment(Constants.ApiKeyEnv);
        if (apiKey is null || apiKey.Trim().Length == 0)
        {
            throw new NexaVoxaException(
                $"No API key. Pass ApiKey or set the {Constants.ApiKeyEnv} environment variable. "
                + "Make one in Dashboard > Developers (an nxa_test_ key is a free sandbox).");
        }

        _apiKey = apiKey.Trim();

        var baseUrl = options.BaseUrl;
        if (baseUrl is null)
        {
            baseUrl = environment(Constants.BaseUrlEnv);
            if (string.IsNullOrEmpty(baseUrl))
            {
                baseUrl = Constants.DefaultBaseUrl;
            }
        }

        BaseUrl = CheckBaseUrl(baseUrl!);
        _timeout = CheckTimeout(options.Timeout ?? Constants.DefaultTimeout, nameof(options.Timeout));
        _maxRetries = CheckMaxRetries(options.MaxRetries ?? Constants.DefaultMaxRetries, nameof(options.MaxRetries));
        if (options.DefaultHeaders is not null)
        {
            foreach (var header in options.DefaultHeaders)
            {
                HttpText.Put(_defaultHeaders, header.Key, header.Value, StringComparison.OrdinalIgnoreCase);
            }
        }

        if (httpClient is null)
        {
            _http = new HttpClient(DefaultHandler(), disposeHandler: true)
            {
                Timeout = Timeout.InfiniteTimeSpan,
            };
            _ownsHttp = true;
        }
        else
        {
            _http = httpClient;
        }

        DelayAsync = Task.Delay;
        NextRandom = () =>
        {
            lock (_randomLock)
            {
                return _random.NextDouble();
            }
        };
        UtcNow = () => DateTimeOffset.UtcNow;

        Agents = new AgentsResource(this);
        Calls = new CallsResource(this);
        Campaigns = new CampaignsResource(this);
        PhoneNumbers = new PhoneNumbersResource(this);
        KnowledgeBases = new KnowledgeBasesResource(this);
        Webhooks = new WebhooksResource(this);
        Billing = new BillingResource(this);
    }

    /// <summary>The version of this library, e.g. <c>0.1.0</c>.</summary>
    public static string LibraryVersion => Constants.LibraryVersion;

    /// <summary>The API's address, as checked (no trailing <c>/</c>).</summary>
    public string BaseUrl { get; }

    /// <summary>Whether the key is a sandbox key (<c>nxa_test_</c>): simulated calls, no charges.</summary>
    public bool IsSandbox => _apiKey.StartsWith(Constants.SandboxKeyPrefix, StringComparison.Ordinal);

    /// <summary>Voice agents: create, configure and delete them, and their publishable keys.</summary>
    public AgentsResource Agents { get; }

    /// <summary>Phone calls and browser calls: place them, read them, erase what was said.</summary>
    public CallsResource Calls { get; }

    /// <summary>Call campaigns: one agent calling a list of contacts.</summary>
    public CampaignsResource Campaigns { get; }

    /// <summary>Phone numbers: your own, bought ones, and texts back.</summary>
    public PhoneNumbersResource PhoneNumbers { get; }

    /// <summary>Knowledge bases: what agents answer from.</summary>
    public KnowledgeBasesResource KnowledgeBases { get; }

    /// <summary>Webhook endpoints: a signed POST to your URL when a call or campaign changes.</summary>
    public WebhooksResource Webhooks { get; }

    /// <summary>Your balance, usage and top-ups.</summary>
    public BillingResource Billing { get; }

    // Swappable for tests: a fake clock, no jitter, no real waiting.
    internal Func<TimeSpan, CancellationToken, Task> DelayAsync { get; set; }

    internal Func<double> NextRandom { get; set; }

    internal Func<DateTimeOffset> UtcNow { get; set; }

    /// <summary>Releases the connections, when the client made its own <see cref="HttpClient"/>.</summary>
    public void Dispose()
    {
        if (_ownsHttp)
        {
            _http.Dispose();
        }
    }

    /// <summary>The address and a masked key; never the whole key.</summary>
    /// <returns>A description of the client.</returns>
    public override string ToString()
    {
        var shown = _apiKey.Length > 12 ? _apiKey.Substring(0, 9) + "..." : "***";
        return $"NexaVoxaClient(BaseUrl: {BaseUrl}, ApiKey: {shown})";
    }

    internal static TimeSpan CheckTimeout(TimeSpan timeout, string name)
    {
        if (timeout == Timeout.InfiniteTimeSpan)
        {
            return timeout;
        }

        if (timeout < TimeSpan.Zero || timeout > Constants.MaxTimeout)
        {
            throw new ArgumentOutOfRangeException(
                name,
                "Timeout must be 0 or more and at most int.MaxValue milliseconds, or Timeout.InfiniteTimeSpan for none.");
        }

        return timeout;
    }

    internal static int CheckMaxRetries(int maxRetries, string name)
    {
        if (maxRetries < 0)
        {
            throw new ArgumentOutOfRangeException(name, "MaxRetries must be 0 or more.");
        }

        return maxRetries;
    }

    private static string CheckBaseUrl(string baseUrl)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        var valid = Uri.TryCreate(trimmed, UriKind.Absolute, out var uri)
            && uri.Host.Length > 0
            && (uri.Scheme == Uri.UriSchemeHttps || (uri.Scheme == Uri.UriSchemeHttp && LocalHosts.Contains(uri.Host)))
            && trimmed.IndexOf('?') < 0
            && trimmed.IndexOf('#') < 0;
        if (!valid)
        {
            throw new NexaVoxaException(
                "BaseUrl must be an https:// URL; http:// is allowed only for localhost, "
                + $"127.0.0.1 and [::1] (got '{trimmed}').");
        }

        return trimmed;
    }

#if NET5_0_OR_GREATER
    private static SocketsHttpHandler DefaultHandler()
    {
        return new SocketsHttpHandler
        {
            // Re-resolve DNS now and then: a long-lived client follows the API to new addresses.
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.All,
        };
    }
#else
    private static HttpClientHandler DefaultHandler()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        if (handler.SupportsAutomaticDecompression)
        {
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        }

        return handler;
    }
#endif
}
