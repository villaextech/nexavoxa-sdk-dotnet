# Changelog

All notable changes to the `NexaVoxa` NuGet package. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and the package uses
[semantic versioning](https://semver.org): while the major version is 0, a minor release can
change the library's interface, and a patch release never does.

## 0.1.1 - 2026-12-14

### Security

- `System.Text.Json` (the one dependency, on `netstandard2.0` only: .NET Framework and other
  .NET Standard apps) goes from 10.0.15 to 10.0.16. 10.0.15 has two high-severity
  denial-of-service advisories, CVE-2026-128145 (GHSA-jhxf-6qff-p2jg) and CVE-2026-136570
  (GHSA-mr7c-36pq-2g89), and NuGet's audit flags it in every build that uses this library. Apps
  on `net8.0` or later use the runtime's own copy and are not affected by this package. They get
  the fix from the .NET runtime's servicing updates.

## 0.1.0 - 2026-12-08

The first release.

### Added

- `NexaVoxaClient` for every public API operation (56 operations): agents and their publishable
  web keys, calls (including browser calls), campaigns, phone numbers, knowledge bases and their
  documents, webhook endpoints, events and deliveries, and billing. `POST /v1/mcp` (for AI
  assistants) is not wrapped.
- Builds for `netstandard2.0` (.NET Framework 4.6.2 or later) and `net8.0`, tested on .NET 8,
  .NET 10 and .NET Framework 4.8. Source-generated JSON: no trimming or Native AOT warnings.
  The assembly is strong-named (public key token `d61ec0c6791b12dc`). Its assembly version is
  `0.1.0.0` and changes only with a minor release while the version is 0.x (and only with a major
  release from 1.0), so a patch release needs no binding redirect; the file version is the whole
  version.
- Configuration from `NexaVoxaClientOptions` or the `NEXAVOXA_API_KEY` and `NEXAVOXA_BASE_URL`
  environment variables, with a 60-second timeout per attempt (`Timeout.InfiniteTimeSpan` for
  none), two retries, default headers and an optional `HttpClient` of your own (on .NET Framework,
  the client's own opens up to 100 connections to the API). `BaseUrl` must be `https://` (`http://`
  only for localhost) and must not hold a user name or password (an `ArgumentException` that does
  not repeat the address). `IsSandbox` tells a sandbox key (`nxa_test_...`) from a live one
  (`nxa_...`), and `ToString()` shows only that prefix, never any of the key's secret characters.
- Typed, immutable response records that keep fields this version does not know in
  `AdditionalProperties`, with the HTTP status, headers and request id in `Response`. Their
  `ToString()` masks the secrets they carry: `WebhookEndpoint.Secret` (`whsec_...`),
  `WebCallKey.PublicKey` (`pk_...`), `WebCall.Token` and `WebCallKey.TurnstileSecret` (`***`), and
  the signature of `CallRecording.Url`.
- Times as `DateTimeOffset?`, UTC when the API sends no offset. A time string this version cannot
  read is `null` instead of failing the whole object or page (the Python and Node.js libraries
  keep times as strings).
- Request bodies that send only the properties you set; `null` is sent where the API takes it.
  Missing required fields throw `ArgumentException` before anything is sent.
- Paging: `Page<T>` for one page at a time, and `...AutoPagingAsync` methods (and `await foreach`
  over a page) for every item.
- An `Idempotency-Key` on every write, the same on every retry. A key of your own that is blank,
  longer than 255 characters, has whitespace at either end, is not printable ASCII, or is given to
  a method that takes none, is refused with `ArgumentException` before sending.
- Retries only where they are safe, with exponential backoff, jitter and `Retry-After` (up to 60
  seconds; a longer one is thrown at once). Reads and deletes: connection errors, timeouts, 408,
  429, 500, 502, 503 and 504. Writes: 429, 503, 409 `idempotency_in_progress`, requests that never
  reached the API, and timeouts when the key protects them (bodies up to 1 MiB). A 5xx on a write
  is thrown, not retried.
- One exception class per error status, with the API's `Code`, `ApiMessage`, field `Errors` and
  `RequestId`; `ApiConnectionException` and `ApiTimeoutException`; `ApiResponseValidationException`
  for a success answer this version cannot read. Cancelling with your `CancellationToken` throws
  `OperationCanceledException`.
- Knowledge base uploads from a path, bytes or a stream (`FileUpload`), sent as one buffered body
  so every retry sends the same bytes.
- Webhook signature verification: `NexaVoxaWebhook.Verify`, `client.Webhooks.Verify` and
  `NexaVoxaWebhook.ComputeSignature`. A malformed signature header, or a negative tolerance,
  throws `WebhookVerificationException`.
- Ids that are empty, `.` or `..` are refused before a URL is built.
