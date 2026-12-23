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
    /// <exception cref="ArgumentException">The address holds a user name or password.</exception>
    public NexaVoxaClient()
        : this(new NexaVoxaClientOptions())
    {
    }

    /// <summary>A client with this API key.</summary>
    /// <param name="apiKey">The API key (<c>nxa_...</c>, or <c>nxa_test_...</c> for the free sandbox).</param>
    /// <exception cref="NexaVoxaException">The key is blank, or the address from <c>NEXAVOXA_BASE_URL</c> is not https.</exception>
    /// <exception cref="ArgumentException">The address from <c>NEXAVOXA_BASE_URL</c> holds a user name or password.</exception>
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
    /// <exception cref="ArgumentException">The address holds a user name or password (<c>user:password@host</c>).</exception>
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

        BaseUrl = CheckBaseUrl(baseUrl!, nameof(options.BaseUrl));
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
        SipTrunks = new SipTrunksResource(this);
        Contacts = new ContactsResource(this);
        Conversations = new ConversationsResource(this);
        Messages = new MessagesResource(this);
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

    /// <summary>
    /// Phone calls and browser calls: place them, read them, erase what was said, and follow and
    /// steer a live one.
    /// </summary>
    public CallsResource Calls { get; }

    /// <summary>Call campaigns: one agent calling a list of contacts.</summary>
    public CampaignsResource Campaigns { get; }

    /// <summary>Phone numbers: your own, bought ones, their inbound config webhook, and texts back.</summary>
    public PhoneNumbersResource PhoneNumbers { get; }

    /// <summary>Outbound SIP trunks: the lines your agents call out on.</summary>
    public SipTrunksResource SipTrunks { get; }

    /// <summary>Contacts: everyone who called, texted or wrote to you, and everyone you added.</summary>
    public ContactsResource Contacts { get; }

    /// <summary>Conversations: everything between you and one contact, and replies to it.</summary>
    public ConversationsResource Conversations { get; }

    /// <summary>Text messages: send them, list them, and check a number's STOP.</summary>
    public MessagesResource Messages { get; }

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

    /// <summary>
    /// The address and the key's kind (<c>nxa_test_...</c> or <c>nxa_...</c>); never any of
    /// the key's secret part.
    /// </summary>
    /// <returns>A description of the client.</returns>
    public override string ToString()
    {
        var shown = _apiKey.StartsWith(Constants.SandboxKeyPrefix, StringComparison.Ordinal)
            ? Constants.SandboxKeyPrefix + "..."
            : _apiKey.StartsWith(Constants.KeyPrefix, StringComparison.Ordinal) ? Constants.KeyPrefix + "..." : "***";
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

    private static string CheckBaseUrl(string baseUrl, string name)
    {
        var trimmed = baseUrl.Trim().TrimEnd('/');
        if (HasUserInfo(trimmed))
        {
            // Not echoed: the address holds a password.
            throw new ArgumentException(
                "BaseUrl must not hold a user name or password (user:password@host); the API key "
                + "is the only credential. The address is not shown here, to keep the password out of logs.",
                name);
        }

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

    // Whether the address has a user name or password before its host. Checked on the text too,
    // so an address Uri cannot read is not echoed with a password in it either.
    private static bool HasUserInfo(string url)
    {
        var start = url.IndexOf("//", StringComparison.Ordinal);
        for (var i = start < 0 ? 0 : start + 2; i < url.Length; i++)
        {
            var ch = url[i];
            if (ch == '@')
            {
                return true;
            }

            if (ch is '/' or '?' or '#' or '\\')
            {
                break; // the end of the host part
            }
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.UserInfo.Length > 0;
    }

#if NET5_0_OR_GREATER
    internal static SocketsHttpHandler DefaultHandler()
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
    internal static HttpClientHandler DefaultHandler()
    {
        var handler = new HttpClientHandler { AllowAutoRedirect = false };
        if (handler.SupportsAutomaticDecompression)
        {
            handler.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
        }

        SetMaxConnections(handler);
        return handler;
    }

    // .NET Framework allows 2 connections to a host by default, so concurrent requests queue
    // (and can time out waiting). 100 matches the Python library's pool. Some platforms
    // (Blazor WebAssembly, some Mono builds) do not support the setting; their default stays.
    private static void SetMaxConnections(HttpClientHandler handler)
    {
        try
        {
            handler.MaxConnectionsPerServer = Constants.MaxConnections;
        }
        catch (NotSupportedException)
        {
            // PlatformNotSupportedException included: keep the platform's default.
        }
    }
#endif
}
