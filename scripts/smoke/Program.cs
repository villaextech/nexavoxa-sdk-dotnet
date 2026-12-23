// A clean-install check of the packed library, run by scripts/smoke.ps1 in a new console app
// that references the .nupkg from a local folder. It makes no network request: the client is
// given a handler that answers from memory.
//
// Usage: dotnet run -- <path to webhook-vectors.json>

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa;

var failures = 0;

void Check(bool ok, string what)
{
    Console.WriteLine((ok ? "ok   " : "FAIL ") + what);
    if (!ok)
    {
        failures++;
    }
}

Console.WriteLine($"NexaVoxa {NexaVoxaClient.LibraryVersion} on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}");

// A client, with a key that is not real (no request ever leaves this process).
using var http = new HttpClient(new CannedHandler());
using var client = new NexaVoxaClient(
    new NexaVoxaClientOptions { ApiKey = "nxa_test_smoke_not_a_real_key", BaseUrl = "https://api.example.invalid" },
    http);
Check(client.IsSandbox, "IsSandbox is true for an nxa_test_ key");
Check(!client.ToString().Contains("not_a_real_key"), "ToString masks the key: " + client);
using (var live = new NexaVoxaClient(new NexaVoxaClientOptions { ApiKey = "nxa_smokeNotARealKey", BaseUrl = "https://api.example.invalid" }))
{
    Check(!live.IsSandbox, "IsSandbox is false for an nxa_ (live) key");
    Check(live.ToString().EndsWith("ApiKey: nxa_...)", StringComparison.Ordinal), "ToString shows only the key's prefix: " + live);
}

// A request and its answer, through the in-memory handler.
var page = await client.Agents.ListAsync();
Check(page.Data.Count == 1 && page.Data[0].Id == 42 && page.Data[0].Name == "Front desk", "agents list parses");
Check(page.Response.RequestId == "req_smoke", "the request id is read");
try
{
    await client.Calls.GetAsync("call_missing");
    Check(false, "a 404 throws NotFoundException");
}
catch (NotFoundException e)
{
    Check(e.Code == "not_found" && e.RequestId == "req_smoke", "a 404 throws NotFoundException: " + e.Message);
}

// A live call's event stream, read to its end.
var events = new System.Collections.Generic.List<string?>();
await foreach (var e in client.Calls.StreamEventsAsync("call_live"))
{
    events.Add(e.Event);
}

Check(events.Count == 2 && events[0] == "transcript" && events[1] == "call.ended", "a live call's events are read until call.ended");

// The shared webhook vectors: every valid one verifies (its timestamp is in the past, so the
// tolerance is widened to reach it) and a tampered body does not.
using var vectors = JsonDocument.Parse(File.ReadAllText(args[0]));
var verified = 0;
foreach (var vector in vectors.RootElement.GetProperty("vectors").EnumerateArray())
{
    var body = Convert.FromBase64String(vector.GetProperty("body_base64").GetString()!);
    var header = vector.GetProperty("header").GetString();
    var secret = vector.GetProperty("secret").GetString()!;
    var name = vector.GetProperty("name").GetString();
    var age = DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(vector.GetProperty("now").GetInt64());
    var tolerance = TimeSpan.FromSeconds(vector.GetProperty("tolerance").GetDouble()) + age.Duration() + TimeSpan.FromHours(1);
    if (vector.GetProperty("valid").GetBoolean())
    {
        var evt = NexaVoxaWebhook.Verify(body, header, secret, tolerance);
        Check(evt.Event is not null, $"webhook vector '{name}' verifies ({evt.Event})");
        verified++;
    }
    else if (name == "tampered_body")
    {
        try
        {
            NexaVoxaWebhook.Verify(body, header, secret, tolerance);
            Check(false, "webhook vector 'tampered_body' is refused");
        }
        catch (WebhookVerificationException e)
        {
            Check(true, "webhook vector 'tampered_body' is refused: " + e.Message);
        }
    }
}

Check(verified > 0, $"{verified} valid webhook vectors verified");

// A delivery signed now verifies with the default tolerance.
var fresh = Encoding.UTF8.GetBytes("{\"id\":\"whd_smoke\",\"object\":\"event\",\"event\":\"call.ended\",\"data\":{}}");
var signature = NexaVoxaWebhook.ComputeSignature(fresh, "whsec_smoke", DateTimeOffset.UtcNow.ToUnixTimeSeconds());
Check(client.Webhooks.Verify(fresh, signature, "whsec_smoke").Id == "whd_smoke", "a fresh signature verifies");

Console.WriteLine(failures == 0 ? "SMOKE PASSED" : $"SMOKE FAILED ({failures})");
return failures == 0 ? 0 : 1;

/// <summary>Answers from memory, so the check never touches the network.</summary>
internal sealed class CannedHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri!.AbsolutePath;
        if (path == "/v1/calls/call_live/events")
        {
            var stream = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    ": keep-alive\r\n\r\n"
                    + "id: 1-0\nevent: transcript\ndata: {\"id\":\"1-0\",\"event\":\"transcript\",\"data\":{\"text\":\"Hi\"}}\n\n"
                    + "event: call.ended\ndata: {\"id\":null,\"event\":\"call.ended\",\"data\":{\"status\":\"completed\"}}\n\n",
                    Encoding.UTF8,
                    "text/event-stream"),
                RequestMessage = request,
            };
            return Task.FromResult(stream);
        }

        var (status, json) = path == "/v1/agents"
            ? (HttpStatusCode.OK, "{\"object\":\"list\",\"data\":[{\"id\":42,\"object\":\"agent\",\"name\":\"Front desk\"}],\"has_more\":false}")
            : (HttpStatusCode.NotFound, "{\"error\":{\"code\":\"not_found\",\"message\":\"No such call.\",\"status\":404}}");
        var response = new HttpResponseMessage(status)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
            RequestMessage = request,
        };
        response.Headers.Add("X-Request-Id", "req_smoke");
        return Task.FromResult(response);
    }
}
