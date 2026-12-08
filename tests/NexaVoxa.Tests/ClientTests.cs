using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>Client settings: key, address, options, lifetime. The environment is faked, never set.</summary>
public class ClientTests
{
    private const string BaseUrlMessage =
        "BaseUrl must be an https:// URL; http:// is allowed only for localhost, 127.0.0.1 and [::1]";

    private static NexaVoxaClient Make(NexaVoxaClientOptions options, Dictionary<string, string>? environment = null, HttpClient? http = null)
    {
        environment ??= new Dictionary<string, string>();
        return new NexaVoxaClient(options, http, name => environment.TryGetValue(name, out var value) ? value : null);
    }

    [Fact]
    public void The_key_comes_from_the_environment_unless_one_is_passed()
    {
        var environment = new Dictionary<string, string> { ["NEXAVOXA_API_KEY"] = " nxa_test_from_env_000 " };
        using var fromEnvironment = Make(new NexaVoxaClientOptions(), environment);
        Assert.True(fromEnvironment.IsSandbox);
        Assert.Equal("NexaVoxaClient(BaseUrl: https://api.nexavoxa.com, ApiKey: nxa_test_...)", fromEnvironment.ToString());

        using var passed = Make(new NexaVoxaClientOptions { ApiKey = "nxa_Argument0000secret" }, environment);
        Assert.False(passed.IsSandbox);
        Assert.Equal("NexaVoxaClient(BaseUrl: https://api.nexavoxa.com, ApiKey: nxa_...)", passed.ToString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void A_missing_key_is_a_clear_error(string? key)
    {
        var error = Assert.Throws<NexaVoxaException>(() => Make(new NexaVoxaClientOptions { ApiKey = key }));
        Assert.Equal(
            "No API key. Pass ApiKey or set the NEXAVOXA_API_KEY environment variable. "
            + "Make one in Dashboard > Developers (an nxa_test_ key is a free sandbox).",
            error.Message);

        if (key is not null)
        {
            Assert.Throws<NexaVoxaException>(() => new NexaVoxaClient(key));
        }
    }

    [Fact]
    public void A_null_key_argument_is_refused()
    {
        Assert.Throws<ArgumentNullException>(() => new NexaVoxaClient((string)null!));
        Assert.Throws<ArgumentNullException>(() => new NexaVoxaClient((NexaVoxaClientOptions)null!));
    }

    [Theory]
    [InlineData("nxa_test_abc", true)]
    [InlineData("nxa_abc", false)]
    [InlineData("nxa_testabc", false)] // a live key whose random part starts with "test"
    [InlineData("nxa_tes", false)]
    [InlineData("NXA_TEST_abc", false)]
    public void IsSandbox_reads_the_key_prefix(string key, bool sandbox)
    {
        using var client = Make(new NexaVoxaClientOptions { ApiKey = key });
        Assert.Equal(sandbox, client.IsSandbox);
    }

    [Fact]
    public void The_address_comes_from_the_argument_the_environment_or_the_default()
    {
        using var fallback = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x" });
        Assert.Equal("https://api.nexavoxa.com", fallback.BaseUrl);

        var environment = new Dictionary<string, string> { ["NEXAVOXA_BASE_URL"] = "http://localhost:8003/" };
        using var fromEnvironment = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x" }, environment);
        Assert.Equal("http://localhost:8003", fromEnvironment.BaseUrl);

        using var passed = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = "https://x.test" }, environment);
        Assert.Equal("https://x.test", passed.BaseUrl);

        var empty = new Dictionary<string, string> { ["NEXAVOXA_BASE_URL"] = string.Empty };
        using var emptyEnvironment = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x" }, empty);
        Assert.Equal("https://api.nexavoxa.com", emptyEnvironment.BaseUrl);
    }

    [Theory]
    [InlineData("https://api.nexavoxa.com")]
    [InlineData("https://api.example.com:8443/")]
    [InlineData("http://localhost:8003")]
    [InlineData("http://127.0.0.1:8000/")]
    [InlineData("http://[::1]:8000")]
    [InlineData("HTTP://LOCALHOST:8003")]
    public void Allowed_addresses(string url)
    {
        using var client = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = url });
        Assert.Equal(url.TrimEnd('/'), client.BaseUrl);
    }

    [Theory]
    [InlineData("api.nexavoxa.com")]
    [InlineData("http://api.nexavoxa.com")] // plain http to a real host would send the key in clear
    [InlineData("http://192.168.1.10:8003")]
    [InlineData("http://localhost.example.com")]
    [InlineData("ftp://api.nexavoxa.com")]
    [InlineData("https://")]
    [InlineData("https://api.nexavoxa.com?x=1")]
    [InlineData("https://api.nexavoxa.com#frag")]
    [InlineData("http://[::1")]
    [InlineData("")]
    public void Refused_addresses(string url)
    {
        var error = Assert.Throws<NexaVoxaException>(() => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = url }));
        Assert.Equal($"{BaseUrlMessage} (got '{url.Trim().TrimEnd('/')}').", error.Message);

        if (url.Length > 0)
        {
            var environment = new Dictionary<string, string> { ["NEXAVOXA_BASE_URL"] = url };
            Assert.Throws<NexaVoxaException>(() => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x" }, environment));
        }
    }

    [Fact]
    public void Retries_and_timeouts_are_checked()
    {
        var retries = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", MaxRetries = -1 }));
        Assert.Equal("MaxRetries", retries.ParamName);

        var negative = Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", Timeout = TimeSpan.FromSeconds(-1) }));
        Assert.Equal("Timeout", negative.ParamName);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", Timeout = TimeSpan.FromDays(30) }));

        using var none = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", Timeout = Timeout.InfiniteTimeSpan, MaxRetries = 0 });
        using var zero = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", Timeout = TimeSpan.Zero });
    }

    [Theory]
    [InlineData("nxa_test_supersecretvalue_123456", "nxa_test_...")]
    [InlineData("nxa_test_ab", "nxa_test_...")]
    [InlineData("nxa_SuperSecretLiveValue123456", "nxa_...")] // live keys: nxa_ and random text
    [InlineData("nxa_Su", "nxa_...")]
    [InlineData("sk_SuperSecretOtherValue", "***")]
    [InlineData("SuperSecret", "***")]
    public void ToString_shows_only_the_kind_of_key(string key, string shown)
    {
        using var client = Make(new NexaVoxaClientOptions { ApiKey = key });
        Assert.Equal($"NexaVoxaClient(BaseUrl: https://api.nexavoxa.com, ApiKey: {shown})", client.ToString());
        Assert.DoesNotContain("Su", client.ToString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("https://user:p4ssw0rd@api.nexavoxa.com")]
    [InlineData("https://p4ssw0rd@api.nexavoxa.com/")]
    [InlineData("http://user:p4ssw0rd@localhost:8003")]
    [InlineData("https://user:p4ssw0rd@api.nexavoxa.com?x=1")] // refused for the password first
    [InlineData("https://user:p4ssw0rd@ho st")] // even when Uri cannot read it
    [InlineData("user:p4ssw0rd@api.nexavoxa.com")]
    public void An_address_with_a_password_is_refused_without_showing_it(string url)
    {
        var error = Assert.Throws<ArgumentException>(() => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = url }));
        Assert.Equal("BaseUrl", error.ParamName);
        Assert.StartsWith(
            "BaseUrl must not hold a user name or password (user:password@host); the API key is the only credential.",
            error.Message,
            StringComparison.Ordinal);
        Assert.DoesNotContain("p4ssw0rd", error.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("api.nexavoxa.com", error.Message, StringComparison.Ordinal);

        var environment = new Dictionary<string, string> { ["NEXAVOXA_BASE_URL"] = url };
        var fromEnvironment = Assert.Throws<ArgumentException>(() => Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x" }, environment));
        Assert.DoesNotContain("p4ssw0rd", fromEnvironment.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void An_at_sign_after_the_host_is_not_a_password()
    {
        using var client = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = "https://api.example.test/team@ops" });
        Assert.Equal("https://api.example.test/team@ops", client.BaseUrl);
    }

    [Fact]
    public void The_library_version_matches_the_assembly_and_the_user_agent()
    {
        // Constants.LibraryVersion must follow <Version> in NexaVoxa.csproj (see RELEASING.md).
        var assembly = typeof(NexaVoxaClient).Assembly;
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion;
        Assert.Equal(informational.Split('+')[0], NexaVoxaClient.LibraryVersion);
        Assert.Matches(@"^\d+\.\d+\.\d+$", NexaVoxaClient.LibraryVersion);
        Assert.Equal(Constants.UserAgent, "nexavoxa-dotnet/" + NexaVoxaClient.LibraryVersion);

        // The assembly version is 0.minor.0.0 while the version is 0.x, then major.0.0.0, so a
        // release that keeps the interface keeps it (RELEASING.md); the file version is the
        // whole version.
        var version = new Version(NexaVoxaClient.LibraryVersion);
        var expected = version.Major == 0 ? new Version(0, version.Minor, 0, 0) : new Version(version.Major, 0, 0, 0);
        Assert.Equal(expected, assembly.GetName().Version);
        Assert.Equal(
            NexaVoxaClient.LibraryVersion + ".0",
            assembly.GetCustomAttribute<AssemblyFileVersionAttribute>()!.Version);
    }

    [Fact]
    public void The_default_handler_opens_up_to_100_connections_on_dotnet_framework()
    {
        // .NET Framework's own default is 2, so concurrent requests would queue and time out.
        using var handler = NexaVoxaClient.DefaultHandler();
#if NETFRAMEWORK
        Assert.Equal(100, handler.MaxConnectionsPerServer);
#else
        Assert.Equal(int.MaxValue, handler.MaxConnectionsPerServer); // SocketsHttpHandler: no limit
#endif
        Assert.False(handler.AllowAutoRedirect);
    }

    [Fact]
    public async Task Disposing_leaves_your_http_client_open_and_closes_its_own()
    {
        using var handler = new FakeHandler();
        handler.Json(200, "{\"id\":42,\"object\":\"agent\"}");
        using var http = new HttpClient(handler);
        var client = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = "https://api.example.test" }, http: http);
        client.Dispose();
        http.CancelPendingRequests(); // still usable: throws once disposed

        // The client's own HttpClient (made, never used here) is disposed with it.
        var own = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = "https://api.example.test" });
        var field = typeof(NexaVoxaClient).GetField("_http", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var ownHttp = (HttpClient)field.GetValue(own)!;
        Assert.Equal(Timeout.InfiniteTimeSpan, ownHttp.Timeout);
        own.Dispose();
        Assert.Throws<ObjectDisposedException>(() => ownHttp.CancelPendingRequests());
        own.Dispose(); // twice is fine

        // A passed-in client keeps working after ours is gone.
        using var again = Make(new NexaVoxaClientOptions { ApiKey = "nxa_test_x", BaseUrl = "https://api.example.test" }, http: http);
        Assert.Equal(42, (await again.Agents.GetAsync(42)).Id);
    }
}
