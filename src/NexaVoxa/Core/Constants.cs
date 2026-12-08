using System;

namespace NexaVoxa.Core;

/// <summary>The settings every NexaVoxa library shares (the Python and Node.js ones too).</summary>
internal static class Constants
{
    public const string LibraryVersion = "0.1.0";
    public const string UserAgent = "nexavoxa-dotnet/" + LibraryVersion;

    public const string DefaultBaseUrl = "https://api.nexavoxa.com";
    public const int DefaultMaxRetries = 2;
    public static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(60);

    public const string ApiKeyEnv = "NEXAVOXA_API_KEY";
    public const string BaseUrlEnv = "NEXAVOXA_BASE_URL";

    // Live keys are "nxa_" and random text; sandbox keys are "nxa_test_" and random text.
    public const string KeyPrefix = "nxa_";
    public const string SandboxKeyPrefix = "nxa_test_";

    // Connections the default .NET Framework handler opens to the API at once (Python's pool
    // is 100 too; .NET Framework's own default is 2).
    public const int MaxConnections = 100;

    public const string IdempotencyHeader = "Idempotency-Key";
    public const int MaxIdempotencyKeyLength = 255;
    public const string RequestIdHeader = "X-Request-Id";
    public const string ReplayedHeader = "Idempotent-Replayed";
    public const string SignatureHeader = "X-NexaVoxa-Signature";

    // Backoff between retries: InitialRetryDelay * 2^attempt, at most MaxRetryDelay, minus up
    // to a quarter of jitter.
    public static readonly TimeSpan InitialRetryDelay = TimeSpan.FromSeconds(0.5);
    public static readonly TimeSpan MaxRetryDelay = TimeSpan.FromSeconds(8);

    // The longest Retry-After the client waits for. The API's per-minute rate limit asks for at
    // most 60 seconds. A longer Retry-After is not waited for: the error is raised at once.
    public static readonly TimeSpan MaxRetryAfter = TimeSpan.FromSeconds(60);

    // The API gives a request body larger than this no idempotency at all (it is not
    // fingerprinted or stored), so such a write is not replayed after a timeout.
    public const int MaxIdempotentBodyBytes = 1024 * 1024;

    public static readonly TimeSpan DefaultWebhookTolerance = TimeSpan.FromSeconds(300);

    // The longest timeout CancellationTokenSource.CancelAfter takes on every platform.
    public static readonly TimeSpan MaxTimeout = TimeSpan.FromMilliseconds(int.MaxValue);
}
