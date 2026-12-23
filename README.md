# NexaVoxa .NET SDK

The official .NET library for the [NexaVoxa](https://nexavoxa.com) API: voice agents that make and
answer phone calls, browser calls, live call controls and events, call campaigns, phone numbers,
SIP trunks, contacts, text messages, conversations, knowledge bases, webhooks and billing. It covers
every operation of the public REST API. It runs on .NET 8 or later and, through
its `netstandard2.0` build, on .NET Framework 4.6.2 or later. Its only dependency on .NET Framework
is `System.Text.Json`; on .NET 8 or later it has none. JSON is read with source-generated
metadata, so the library builds with no trimming or Native AOT warnings.

- typed requests and responses, with `async` methods that take a `CancellationToken`;
- lists that page themselves (`await foreach`);
- a live call's events as an `IAsyncEnumerable`, reconnecting by itself until the call ends;
- automatic retries with backoff, honouring `Retry-After`;
- an `Idempotency-Key` on every write, reused on each retry. A write is retried only when the
  API refused it or never received it, or when a timed-out request can be replayed safely by its
  key; a server error on a write is raised, not retried. Bodies over 1 MiB (very large campaigns
  or uploads) are not covered by the key: see [Limits](#limits);
- typed exceptions carrying the HTTP status, error code and request id;
- webhook signature verification;
- sandbox keys (`nxa_test_...`): calls are simulated, so nobody is phoned and no call is charged.

The MCP endpoint (`POST /v1/mcp`) is for AI assistants and is not wrapped here; see the
[MCP guide](https://nexavoxa.com/help/integrations/platforms/mcp).

Documentation: the [API reference](https://nexavoxa.com/help/api-reference) and the
[API quickstart](https://nexavoxa.com/help/integrations/platforms/api-quickstart). There are also
libraries for Python ([`nexavoxa` on PyPI](https://pypi.org/project/nexavoxa/)) and Node.js
([`nexavoxa` on npm](https://www.npmjs.com/package/nexavoxa)), with the same behaviour.

## Install

```sh
dotnet add package NexaVoxa
```

| Your app runs on | Supported |
|---|---|
| .NET 8 or later | Yes (the `net8.0` build, no dependencies) |
| .NET 5–7, .NET Core 2.0–3.1 | Builds and runs (the `netstandard2.0` build), untested; these are out of Microsoft support (see below) |
| .NET Framework 4.7.2 or later | Yes (the `netstandard2.0` build) |
| .NET Framework 4.6.2–4.7.1 | Works, but Microsoft recommends 4.7.2 or later for .NET Standard libraries |
| .NET Framework 4.6.1 or earlier | No |

On .NET 5–7 and .NET Core 2.0–3.1, the build warns, from the System.Text.Json 10 package the
library depends on there: "System.Text.Json 10.0.x doesn't support net6.0 and has not been tested
with it". A project that treats warnings as errors then fails to build. To build anyway, at your
own risk, add `<SuppressTfmSupportBuildWarnings>true</SuppressTfmSupportBuildWarnings>` to your
project file; better, move to .NET 8 or later.

Every change is tested on .NET 8, .NET 10 and .NET Framework 4.8. The assembly is strong-named
(public key token `d61ec0c6791b12dc`), so strong-named .NET Framework apps can reference it.

## Quick start

Create an API key in the dashboard under Developers. A **sandbox** key (`nxa_test_...`) places
simulated calls: nobody is phoned and nothing is charged, so start with one. Live keys start with
`nxa_` and place real calls.

```csharp
using NexaVoxa;
using NexaVoxa.Models;

using var client = new NexaVoxaClient(); // reads NEXAVOXA_API_KEY (nxa_test_...)

var agents = await client.Agents.ListAsync();
var agent = agents.Data[0];

var call = await client.Calls.CreateAsync(new CallCreateParams
{
    AgentId = agent.Id,
    To = "+14155550100",
    Variables = new Dictionary<string, object?> { ["first_name"] = "Sam" },
});
Console.WriteLine($"{call.Id} {call.Status}");

var done = await client.Calls.GetAsync(call.Id);
Console.WriteLine(done.Summary);
```

With no key, the client reads `NEXAVOXA_API_KEY` from the environment. To pass one:
`new NexaVoxaClient("nxa_test_...")`. Make one client and reuse it: it is thread-safe and keeps a
pool of connections. With dependency injection, register it as a singleton.

## Resources

Methods are PascalCase with an `Async` suffix, and grouped by resource: `client.Agents`,
`client.Calls`, `client.Campaigns`, `client.PhoneNumbers`, `client.SipTrunks`, `client.Contacts`,
`client.Messages`, `client.Conversations`, `client.KnowledgeBases`, `client.Webhooks` and
`client.Billing`. Request bodies are classes named `...Params` in
`NexaVoxa.Models` whose properties map to the API's fields (`AgentId` is `agent_id`). Every method
also takes [`RequestOptions`](#per-request-options) and a `CancellationToken`, last.

A request body sends only the properties you set. On an update, a property you never set is left
as it is, and setting one to `null` sends `null` where the API takes it (it clears the value):

```csharp
await client.Agents.UpdateAsync(42, new AgentUpdateParams { WelcomeMessage = null }); // greeting off
```

### Agents

```csharp
var templates = await client.Agents.ListTemplatesAsync();
var options = await client.Agents.GetOptionsAsync(); // providers, models, voices, languages

var agent = await client.Agents.CreateAsync(new AgentCreateParams
{
    TemplateId = templates.Data[0].Id,
    Name = "Front desk",
});
// or from a description: new AgentCreateParams { Description = "Books cleanings for a dental clinic." }

await client.Agents.UpdateAsync(agent.Id, new AgentUpdateParams
{
    WelcomeMessage = "Hi, this is Bright Smile Dental. How can I help?",
    MaxDurationSecs = 600,
});
var one = await client.Agents.GetAsync(agent.Id);
await foreach (var a in client.Agents.ListAutoPagingAsync())
{
    Console.WriteLine($"{a.Id} {a.Name}");
}
await client.Agents.DeleteAsync(agent.Id);
```

Publishable keys (`pk_...`) let a web page start a browser call with one agent:

```csharp
var key = await client.Agents.WebKeys.CreateAsync(agent.Id, new WebCallKeyCreateParams
{
    Name = "Website",
    AllowedOrigins = new[] { "https://www.example.com" },
    DailyCallLimit = 200,
});
var keys = await client.Agents.WebKeys.ListAsync(agent.Id);
await client.Agents.WebKeys.UpdateAsync(agent.Id, key.Id, new WebCallKeyUpdateParams { Enabled = false });
await client.Agents.WebKeys.DeleteAsync(agent.Id, key.Id);
```

### Calls

```csharp
var call = await client.Calls.CreateAsync(new CallCreateParams
{
    AgentId = 42,
    To = "+14155550100",
    ContactName = "Sam Lee",
    Variables = new Dictionary<string, object?> { ["appointment"] = "Tuesday 3pm" },
    Metadata = new Dictionary<string, object?> { ["crm_id"] = "lead_981" }, // echoed back on the call and in webhooks
});

var full = await client.Calls.GetAsync(call.Id); // transcript, summary, captured data, cost

await foreach (var c in client.Calls.ListAutoPagingAsync(new CallListParams
{
    Status = CallStatus.Completed,
    CreatedAfter = new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero),
    To = "+14155550100",
}))
{
    Console.WriteLine($"{c.Id} {c.DurationSecs} {c.Outcome?.Value}");
}

await client.Calls.SetOutcomeAsync(call.Id, new CallOutcomeSetParams
{
    Outcome = CallOutcomes.Booked,
    Detail = "Cleaning on Tuesday",
});

var recording = await client.Calls.GetRecordingAsync(call.Id); // a short-lived download URL
Console.WriteLine(recording.Url);

// Erase what was said (recording, transcript, summary, sentiment, and the webhook deliveries
// carrying the transcript), for a GDPR or CCPA deletion request. The call record and its cost
// stay. This does not hang up a call in progress.
await client.Calls.EraseAsync(call.Id);
```

Browser calls. From your server, with your API key, then hand `Url` and `Token` to the page,
which joins with [`livekit-client`](https://www.npmjs.com/package/livekit-client):

```csharp
var web = await client.Calls.CreateWebAsync(new WebCallCreateParams
{
    AgentId = 42,
    Metadata = new Dictionary<string, object?> { ["visitor"] = "v_123" },
});
// send web.Url and web.Token to the browser
```

A web page can also start one with a publishable key and no API key
(`POST /v1/calls/web/browser`). `client.Calls.CreateBrowserAsync` sends that request without your
API key, for testing a key's settings from a server; set `Origin` to an origin the key allows.

#### Live calls

Follow a call as it happens. `StreamEventsAsync` starts with everything since the call began,
then gives each event as it comes, and ends after `call.ended`:

```csharp
await foreach (var e in client.Calls.StreamEventsAsync(call.Id))
{
    switch (e.Event)
    {
        case CallEventType.Transcript:
            Console.WriteLine($"{e.Data!["role"].GetString()}: {e.Data["text"].GetString()}");
            break;
        case CallEventType.CallEnded:
            Console.WriteLine($"ended: {e.Data!["status"].GetString()}");
            break;
        // agent.state, tool.started, tool.finished, mute.changed, call.transfer, command.result,
        // and kinds added later: skip what you don't use.
    }
}
```

The API closes the stream after an hour, and a connection can drop: the library then connects
again with `Last-Event-ID` and carries on after the last event it got. To resume later yourself,
pass the last `CallEvent.Id` you handled as `lastEventId`. A call that is over (its events are
kept 15 minutes) is a `ConflictException` with code `call_not_live`. See [Timeouts](#timeouts) for
how long the stream may stay silent.

Steer a live call from anywhere, while the call runs:

```csharp
await client.Calls.SayAsync(call.Id, new CallSayParams { Text = "One moment while I check that for you." });
await client.Calls.MuteAsync(call.Id, new CallMuteParams { Target = MuteTarget.Caller }); // or no body: mute the agent
await client.Calls.UnmuteAsync(call.Id, new CallMuteParams { Target = MuteTarget.Caller });
await client.Calls.TransferAsync(call.Id, new CallTransferParams
{
    To = "+14155550199", // or a SIP address
    Message = "I'll put you through to the billing team now.",
});
await client.Calls.SayAsync(call.Id, new CallSayParams { Text = "Thanks for calling. Goodbye!", EndAfter = true });
await client.Calls.EndAsync(call.Id); // hang up at once
```

Each returns a `CallAction` once the agent has the command: `Status` is `done` for a mute or
unmute and `started` for the others, whose results come as `command.result` and `call.transfer`
events. A call that is over is a `ConflictException` with code `call_not_live`; `agent_muted`
means the agent was asked to speak while muted. A `504 agent_timeout` (the agent did not answer
within five seconds and may still do it) is thrown, not retried: send it again with the same
`IdempotencyKey`, and the agent still does it only once.

### Campaigns

```csharp
var campaign = await client.Campaigns.CreateAsync(new CampaignCreateParams
{
    Name = "December reminders",
    AgentId = 42, // the agent needs MaxDurationSecs set
    Contacts = new[]
    {
        new CampaignContactParams
        {
            To = "+14155550100",
            Name = "Sam Lee",
            Variables = new Dictionary<string, object?> { ["appointment"] = "Tuesday 3pm" },
        },
        new CampaignContactParams { To = "+14155550101", Name = "Ana Ruiz" },
    },
    MaxConcurrentCalls = 2,
});

await client.Campaigns.StartAsync(campaign.Id);
await client.Campaigns.PauseAsync(campaign.Id);
await client.Campaigns.ResumeAsync(campaign.Id);
var progress = (await client.Campaigns.GetAsync(campaign.Id)).Progress;

await foreach (var result in client.Campaigns.ListResultsAutoPagingAsync(campaign.Id))
{
    Console.WriteLine($"{result.To} {result.Status} {result.Outcome}");
}

await client.Campaigns.CancelAsync(campaign.Id);
await foreach (var c in client.Campaigns.ListAutoPagingAsync())
{
    Console.WriteLine($"{c.Name} {c.Status}");
}
await client.Campaigns.DeleteAsync(campaign.Id);
```

### Phone numbers

```csharp
var numbers = await client.PhoneNumbers.ListAsync();

// A number you already have with your SIP provider:
var registered = await client.PhoneNumbers.RegisterAsync(new PhoneNumberRegisterParams
{
    PhoneNumber = "+14155550102",
    Name = "Main line",
    AgentId = 42,
});

// Or buy one on your connected carrier account:
var available = await client.PhoneNumbers.SearchAvailableAsync(new AvailableNumberSearchParams
{
    Country = "US",
    AreaCode = "415",
});
var bought = await client.PhoneNumbers.PurchaseAsync(new PhoneNumberPurchaseParams
{
    PhoneNumber = available.Data[0].PhoneNumber,
    AgentId = 42,
});

await client.PhoneNumbers.AssignAsync(registered.Id, new PhoneNumberAssignParams { AgentId = 43 });

// Text replies to your numbers:
var status = await client.PhoneNumbers.GetReplyStatusAsync(new[] { "+14155550102" });
await client.PhoneNumbers.EnableRepliesAsync(registered.Id);

var number = await client.PhoneNumbers.GetAsync("+14155550102"); // its id (ST_...) or the number itself

// Ask your server which agent answers each inbound call, and with what variables:
var hooked = await client.PhoneNumbers.UpdateAsync(number.Id, new PhoneNumberUpdateParams
{
    InboundConfigUrl = "https://api.example.com/nexavoxa/inbound",
});
// hooked.InboundConfigSecret (whsec_...) signs those requests. It is returned only the first time
// the URL is set, and by RotateInboundConfigSecretAsync: store it.
var test = await client.PhoneNumbers.TestInboundConfigAsync(number.Id); // a signed sample call, no real call
Console.WriteLine($"{test.Ok} {test.AgentId} {test.Error}");
await client.PhoneNumbers.RotateInboundConfigSecretAsync(number.Id);

await client.PhoneNumbers.UnassignAsync(number.Id); // stop answering it, keep the number
await client.PhoneNumbers.DeleteAsync(number.Id); // remove it from NexaVoxa (your carrier still bills it)
```

### SIP trunks

The outbound trunks your agents call out on:

```csharp
var trunk = await client.SipTrunks.CreateAsync(new SipTrunkCreateParams
{
    Name = "Main line",
    Address = "example.pstn.twilio.com",
    PhoneNumber = "+14155550100",
    AuthUsername = "nexavoxa",
    AuthPassword = Environment.GetEnvironmentVariable("SIP_TRUNK_PASSWORD"), // never returned
});

await client.Calls.CreateAsync(new CallCreateParams { AgentId = 42, To = "+14155550123", FromTrunkId = trunk.Id });

var trunks = await client.SipTrunks.ListAsync(); // without FromTrunkId, calls use the first one
var one = await client.SipTrunks.GetAsync(trunk.Id); // HasPassword says whether one is set
await client.SipTrunks.DeleteAsync(trunk.Id);
```

### Contacts

Everyone who called, texted or wrote to you, and everyone you added:

```csharp
var contact = await client.Contacts.CreateAsync(new ContactCreateParams
{
    Phone = "+14155550123",
    Name = "Maria Lopez",
    Tags = new[] { "cleaning" },
});
// contact.Created is false when you already had them: the contact comes back unchanged.

await client.Contacts.UpdateAsync(contact.Id, new ContactUpdateParams { Status = ContactStatus.Customer });
var full = await client.Contacts.GetAsync(contact.Id); // with Notes

await foreach (var c in client.Contacts.ListAutoPagingAsync(new ContactListParams { Search = "maria" }))
{
    Console.WriteLine($"{c.Id} {c.DisplayName} {c.SmsOptedOut}");
}

await client.Contacts.DeleteAsync(contact.Id); // with their messages and notes, for good
```

### Messages

Text messages, sent from the Twilio number you connected:

```csharp
var sent = await client.Messages.SendAsync(
    new MessageSendParams { To = "+14155550123", Body = "Hi Maria, your cleaning is on Tuesday at 3pm." },
    new RequestOptions { IdempotencyKey = "reminder-981-sms" }); // a retry can't text them twice
Console.WriteLine($"{sent.Id} {sent.Status}"); // queued, then sent, delivered or failed

var now = await client.Messages.GetAsync(sent.Id);
if (now.Status == MessageStatus.Failed)
{
    Console.WriteLine($"{now.Error?.Code} {now.Error?.Message}"); // Twilio's code, our message
}

var stop = await client.Messages.GetOptOutStatusAsync("+14155550123"); // OptedOut after they replied STOP
await foreach (var m in client.Messages.ListAutoPagingAsync(new MessageListParams { Direction = MessageDirection.Inbound }))
{
    Console.WriteLine($"{m.From}: {m.Body}");
}
```

Someone who replied STOP is not texted: `SendAsync` throws a `ConflictException` with code
`recipient_opted_out`. A text Twilio refuses comes back with `Status` `failed` and the reason in
`Error`. With a sandbox key nothing is sent or stored.

### Conversations

Everything between you and one contact (texts, website chat, Facebook and Instagram messages,
calls, missed calls and notes). A conversation's id is its contact's id:

```csharp
await foreach (var c in client.Conversations.ListAutoPagingAsync()) // newest activity first
{
    Console.WriteLine($"{c.Contact?.DisplayName}: {c.UnreadCount} unread, {c.LastItem?.Preview}");
}

var conversation = await client.Conversations.GetAsync(contact.Id); // with a page of Items
await foreach (var item in client.Conversations.ListItemsAutoPagingAsync(contact.Id)) // every item, newest first
{
    if (item.Type == ConversationItemType.Message)
    {
        Console.WriteLine($"{item.Message!.Direction}: {item.Message.Body}");
    }
}

// On the channel they last wrote on, or the one you name (see conversation.ReplyChannels):
var reply = await client.Conversations.ReplyAsync(contact.Id, new ConversationReplyParams { Body = "Great, see you on Tuesday." });
await client.Conversations.MarkReadAsync(contact.Id, new ConversationReadParams { UpTo = conversation.ReadUpTo });
```

### Knowledge bases

```csharp
var kb = await client.KnowledgeBases.CreateAsync(new KnowledgeBaseCreateParams
{
    Name = "Clinic FAQ",
    Text = "We are open 9 to 5, Monday to Friday.",
    Urls = new[] { "https://www.example.com/faq" },
});

await client.KnowledgeBases.Documents.AddAsync(kb.Id, new DocumentAddParams { Text = "We take most insurance plans." });
await client.KnowledgeBases.Documents.AddAsync(kb.Id, new DocumentAddParams { Url = "https://www.example.com/prices" });
await client.KnowledgeBases.Documents.UploadAsync(kb.Id, FileUpload.FromPath("price-list.pdf"));

await foreach (var doc in client.KnowledgeBases.Documents.ListAutoPagingAsync(kb.Id))
{
    Console.WriteLine($"{doc.Id} {doc.Status}");
}
// A web page's document id is its URL; it is percent-encoded for you.
var page = await client.KnowledgeBases.Documents.GetAsync(kb.Id, "https://www.example.com/prices");
await client.KnowledgeBases.Documents.DeleteAsync(kb.Id, page.Id);

await client.Agents.UpdateAsync(42, new AgentUpdateParams { KnowledgeBaseId = kb.Id });

var kbs = await client.KnowledgeBases.ListAsync();
var one = await client.KnowledgeBases.GetAsync(kb.Id);
await client.KnowledgeBases.DeleteAsync(kb.Id);
```

### Webhooks

```csharp
var events = await client.Webhooks.ListEventTypesAsync(); // every event name, and the "*" wildcard

var endpoint = await client.Webhooks.CreateAsync(new WebhookEndpointCreateParams
{
    Url = "https://www.example.com/nexavoxa-webhook",
    Events = new[] { "call.ended", "call.failed" },
});
// endpoint.Secret (whsec_...) is returned only here (and by RotateSecretAsync): store it.

await client.Webhooks.TestAsync(endpoint.Id, new WebhookTestParams { Event = "call.ended" });
await foreach (var d in client.Webhooks.ListDeliveriesAutoPagingAsync(
    endpoint.Id, new WebhookDeliveryListParams { Status = WebhookDeliveryStatus.Failed }))
{
    await client.Webhooks.RetryDeliveryAsync(endpoint.Id, d.Id);
}

var rotated = await client.Webhooks.RotateSecretAsync(endpoint.Id);
await client.Webhooks.UpdateAsync(endpoint.Id, new WebhookEndpointUpdateParams { Enabled = false });
var endpoints = await client.Webhooks.ListAsync();
await client.Webhooks.DeleteAsync(endpoint.Id);
```

To check a delivery, see [Verifying webhooks](#verifying-webhooks).

### Billing

```csharp
var balance = await client.Billing.GetBalanceAsync();
Console.WriteLine($"{balance.BalanceCents / 100} {balance.Currency}");

var usage = await client.Billing.GetUsageAsync(new UsageParams
{
    From = new DateTime(2026, 12, 1),
    To = new DateTime(2026, 12, 31),
    GroupBy = UsageGroupBy.Agent,
});

// A card payment page for a person to open (a placeholder with a sandbox key):
var link = await client.Billing.CreateTopUpLinkAsync(new TopUpLinkCreateParams { AmountCents = 5000 });
Console.WriteLine(link.Url);
```

## Paging

Lists that page (`Agents.ListAsync`, `Calls.ListAsync`, `Campaigns.ListAsync`,
`Campaigns.ListResultsAsync`, `Contacts.ListAsync`, `Messages.ListAsync`,
`Conversations.ListAsync`, `KnowledgeBases.ListAsync`, `KnowledgeBases.Documents.ListAsync`,
`Webhooks.ListDeliveriesAsync`) return a `Page<T>`, and each has an `...AutoPagingAsync` twin
that returns every item of every page. A conversation's items come a page at a time in
`Conversations.GetAsync`, and all of them from `Conversations.ListItemsAutoPagingAsync`:

```csharp
// One page:
var page = await client.Calls.ListAsync(new CallListParams { Limit = 50 });
// page.Data: up to 50 calls; page.HasMore: whether there are more

if (page.HasNextPage)
{
    var next = await page.GetNextPageAsync();
}

// Every item of every page. Pages are fetched one at a time, as you go.
await foreach (var call in client.Calls.ListAutoPagingAsync(new CallListParams { Limit = 100 }))
{
    Console.WriteLine(call.Id);
}

// A page is itself async-enumerable: its items, then those of the pages after it.
await foreach (var call in page) { }

// Or page by page:
await foreach (var p in page.IteratePagesAsync())
{
    Console.WriteLine(p.Data.Count);
}
```

The cursor is sent as `starting_after` for you: the last item's id, or for conversations (and
their items) the `next_starting_after` the API sent, which is a place in the list rather than an
id. The other lists (`Agents.ListTemplatesAsync`, `Agents.WebKeys.ListAsync`,
`PhoneNumbers.ListAsync`, `PhoneNumbers.SearchAvailableAsync`, `SipTrunks.ListAsync`,
`Webhooks.ListAsync`, `Webhooks.ListEventTypesAsync`) come back whole, as one object with a
`Data` list (and, for webhook lists, `Events`).

## Errors

An answer the API refuses throws an `ApiException` subclass:

| Status | Class |
| --- | --- |
| 400 | `BadRequestException` |
| 401 | `AuthenticationException` |
| 402 | `InsufficientBalanceException` |
| 403 | `PermissionDeniedException` |
| 404 | `NotFoundException` |
| 409 | `ConflictException` |
| 422 | `UnprocessableEntityException` |
| 429 | `RateLimitException` |
| 5xx | `InternalServerException` |
| others | `ApiException` |

```csharp
try
{
    await client.Calls.CreateAsync(new CallCreateParams { AgentId = 42, To = "+14155550100" });
}
catch (InsufficientBalanceException)
{
    // top up, then try again
}
catch (UnprocessableEntityException e)
{
    foreach (var field in e.Errors)
    {
        Console.WriteLine($"{field.Field}: {field.Message}");
    }
}
catch (ApiException e)
{
    Console.WriteLine($"{e.StatusCode} {e.Code} {e.ApiMessage} {e.RequestId}");
}
```

Every `ApiException` has `StatusCode`, `Code` (such as `validation_error` or
`insufficient_balance`), `ApiMessage`, `Errors` (one entry per bad field, when the API lists
them), `RequestId` (quote it when you contact support), `Headers`, the raw `RawBody` and the
parsed `Body`. `RateLimitException.RetryAfter` is the `Retry-After` header, or null. `Message`
reads `[422 validation_error] The message (request_id: req_...)`. When something other than the
API answers (a proxy's HTML error page), `ApiMessage` is `HTTP <status>` and a short plain-text
excerpt; the whole page is in `RawBody`.

Other exceptions:

- `ApiConnectionException`: the request did not get an answer. `ApiTimeoutException` is a
  subclass of it.
- `OperationCanceledException`: your `CancellationToken` cancelled the request.
- `ApiResponseValidationException`: the API answered with success, but the answer cannot be read
  (it is not JSON, or does not match this version's types). It has `StatusCode`, `RequestId` and
  `RawBody`.
- `WebhookVerificationException`: see [Verifying webhooks](#verifying-webhooks).

Every exception thrown once a request is under way, except a cancellation, derives from
`NexaVoxaException`. Invalid arguments and unreadable files throw standard exceptions instead,
before anything is sent: `ArgumentException` (or `ArgumentNullException` and
`ArgumentOutOfRangeException`) for a bad argument (a missing required field, a blank
`IdempotencyKey`, an id of `..`, a timeout out of range), and the platform's own exception (such
as `FileNotFoundException`) for a file that cannot be read for an upload.

## Retries

A failed request is retried up to twice by default, with exponential backoff (0.5 s, 1 s, 2 s and
so on, up to 8 s, with jitter). What is retried depends on whether sending the request again could
do something twice.

**Reads and deletes** (GET and DELETE) are retried after a connection error, a timeout, or a 408,
429, 500, 502, 503 or 504. A retried DELETE whose first attempt worked but whose answer was lost
throws `NotFoundException`: the library does not turn that into a success, so treat a 404 from a
delete you retried as "already gone".

**Writes** (POST and PATCH) carry an Idempotency-Key, and are retried only when the API refused
them or never received them, or when a request that timed out can be safely replayed by its key:

- a 429 or 503 (the API sends these before acting), or a 409 `idempotency_in_progress` (the
  first attempt is still running);
- a connection that could not be opened, so nothing was sent;
- a timeout or a dropped connection, only when the body is at most 1 MiB: the API then answers the
  retry from the first attempt instead of running it again.

A 500, 502 or 504 on a write is thrown, not retried: the write may have happened. Any 409 other
than `idempotency_in_progress` is thrown as a `ConflictException` too, never retried. In particular
`idempotency_result_unknown` means an earlier attempt with the same key started and failed after
it may have taken effect (a 500 or 502, or no answer at all), so the API ran nothing this time, and
a retry with that key would only get the same 409. `Calls.CreateBrowserAsync` has no
Idempotency-Key, so it is retried only after a 429 or a connection that could not be opened.

**On a 500 or 502, or a 409 `idempotency_result_unknown`: check whether the action happened.** Look
for what the request would have made: `Calls.ListAsync` with `To` for a call, `Messages.ListAsync`
for a text, `PhoneNumbers.ListAsync` for a number, and so on. **If it did not happen, send it again
with a new `IdempotencyKey`.**

```csharp
try
{
    await client.Messages.SendAsync(body, new RequestOptions { IdempotencyKey = key });
}
catch (ConflictException e) when (e.Code == "idempotency_result_unknown")
{
    // Look for the text with Messages.ListAsync; if it is not there, send it with a new key.
}
```

A timeout while the connection is still being opened counts as "may have been sent" (the safe
direction: the client cannot tell it from a timeout after sending), so a browser call, or a write
over 1 MiB such as a big upload, is not retried after one. The Python library tells the two apart
and retries those.

`Calls.StreamEventsAsync` connects like a read (retried after a 429 `stream_limit`, a 503 and the
rest), and reconnects by itself when the stream closes or drops before `call.ended`. It gives up,
with `ApiConnectionException`, after `MaxRetries` reconnects in a row that received nothing.

When the API sends `Retry-After` (as it does on a 429), the client waits that long. A wait over 60
seconds is not waited: the exception is thrown at once, with `RetryAfter` set, for you to schedule
the retry.

```csharp
using var client = new NexaVoxaClient(new NexaVoxaClientOptions { MaxRetries = 4 }); // or 0 to turn retries off
await client.Calls.GetAsync("call_abc", new RequestOptions { MaxRetries = 0 }); // per request
```

## Idempotency

Every POST and PATCH (except `Calls.CreateBrowserAsync`) is sent with an `Idempotency-Key`
header. The library makes a random one per call and reuses it for that call's retries. Pass your
own (printable ASCII, up to 255 characters, with no space at either end; anything else is an
`ArgumentException` before sending) to make a write safe to repeat across process restarts, for
example the id of the job that places a call:

```csharp
var call = await client.Calls.CreateAsync(
    new CallCreateParams { AgentId = 42, To = "+14155550100" },
    new RequestOptions { IdempotencyKey = "reminder-job-981" });

var replayed = call.Response!.IdempotentReplayed; // true when this is the stored answer to an earlier request
```

The API keeps the first answer for 24 hours (per API key) and returns it to any request with the
same key and the same body. The same key with a different body is refused with a 422
`idempotency_key_reused`. Uploads sent with your own key are built byte for byte the same each
time, so they replay too. What the API does not keep: an answer of 5xx, 429, 401, 402 or 403 (the
same key then runs the request again), and anything for a body over 1 MiB (see
[Limits](#limits)). A key whose first request failed after it may have taken effect (a 500 or
502, or no answer) gets a 409 `idempotency_result_unknown` for 24 hours: check, then use a new key
(see [Retries](#retries)). A key on a method that takes none (a GET or DELETE, or the browser call)
is an `ArgumentException`.

## Limits

A request body over 1 MiB (1,048,576 bytes), such as a very large campaign or a big upload, is not
protected by the Idempotency-Key: the API runs every copy it receives. The client therefore does
not retry such a request after a timeout or a dropped connection (only after a 429, a 503 or a
connection that could not be opened). For a very large campaign, keep each request under 1 MiB
where you can (split the contacts over several campaigns), and before retrying one yourself, check
`Campaigns.ListAsync` for a campaign that was already created.

## Uploads

`KnowledgeBases.Documents.UploadAsync` takes a PDF with selectable text, a `.txt` or a `.md` file,
up to 10 MB. The file can be:

```csharp
await client.KnowledgeBases.Documents.UploadAsync(kb.Id, FileUpload.FromPath("faq.pdf")); // a path

await client.KnowledgeBases.Documents.UploadAsync(
    kb.Id,
    FileUpload.FromBytes(Encoding.UTF8.GetBytes("Open 9 to 5."), "hours.txt"), // bytes; the extension tells the API the type
    new DocumentUploadParams { Title = "Opening hours", DocId = "hours" });

using var stream = File.OpenRead("faq.pdf");
await client.KnowledgeBases.Documents.UploadAsync(kb.Id, FileUpload.FromStream(stream)); // a stream (a FileStream's name is used)
```

The file is read into memory when the `FileUpload` is made (the API needs its length, and every
retry sends the same bytes), so a stream is read once, to its end, and is not closed. The content
type comes from the extension (`.pdf`, `.txt`, `.md`, `.markdown`) unless you give one. A path
that cannot be read throws the platform's own exception (such as `FileNotFoundException`), before
anything is sent. A request over 1 MiB is not protected by the Idempotency-Key (see
[Limits](#limits)).

## Verifying webhooks

Each delivery is signed with your endpoint's secret in the `X-NexaVoxa-Signature` header.
`NexaVoxaWebhook.Verify` (or `client.Webhooks.Verify`) checks it and returns the event. It needs
the **raw** request body, exactly as received, not parsed JSON. In ASP.NET Core:

```csharp
using NexaVoxa;

app.MapPost("/nexavoxa-webhook", async (HttpRequest request) =>
{
    using var body = new MemoryStream();
    await request.Body.CopyToAsync(body);
    try
    {
        var evt = NexaVoxaWebhook.Verify(
            body.ToArray(),
            request.Headers[NexaVoxaWebhook.SignatureHeader].ToString(),
            builder.Configuration["NexaVoxa:WebhookSecret"]!); // whsec_...
        if (evt.Event == "call.ended")
        {
            Console.WriteLine($"call ended {evt.Data!["id"].GetString()}");
        }

        return Results.Ok();
    }
    catch (WebhookVerificationException)
    {
        return Results.BadRequest();
    }
});
```

`Verify` also takes the body as a `string`, and the headers as a collection
(an `HttpHeaders`, or a dictionary of `string`), finding the header in any letter case.

A signature older (or newer) than 5 minutes is refused; change that with the `tolerance`
argument (a `TimeSpan`, 0 or more). A malformed header (a timestamp that is not digits, a `v1`
that is not 64 lowercase hex characters, anything not ASCII) is a `WebhookVerificationException`
too. Deliveries are retried, and the event's `Id` stays the same across retries, so use it to skip
one you have handled. Verifying needs no API key and makes no request.
`NexaVoxaWebhook.ComputeSignature` signs a body, for your own tests.

## Timeouts

Each attempt times out after 60 seconds by default and throws `ApiTimeoutException` (after any
retries; see [Retries](#retries) for when a timed-out write is retried). The time covers reading
the whole answer, not only its headers.

```csharp
using var client = new NexaVoxaClient(new NexaVoxaClientOptions { Timeout = TimeSpan.FromSeconds(20) });
await client.KnowledgeBases.Documents.UploadAsync(
    kb.Id, FileUpload.FromPath("big.pdf"), null, new RequestOptions { Timeout = TimeSpan.FromMinutes(2) });
```

`Timeout.InfiniteTimeSpan` means no timeout. Other values must be from 0 to `int.MaxValue`
milliseconds (about 24.8 days); anything else is an `ArgumentOutOfRangeException`.

On `Calls.StreamEventsAsync`, the timeout is how long the stream may stay silent before the
library reconnects. The API sends a keep-alive every 15 seconds, so keep it longer than that.

To cancel a request, pass a `CancellationToken`; the call then throws
`OperationCanceledException` (also while it waits to retry):

```csharp
using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
try
{
    await client.Calls.ListAsync(cancellationToken: cts.Token);
}
catch (OperationCanceledException) when (cts.IsCancellationRequested)
{
    // cancelled
}
```

## Configuration

```csharp
using var client = new NexaVoxaClient(new NexaVoxaClientOptions
{
    ApiKey = "nxa_test_...", // default: the NEXAVOXA_API_KEY environment variable
    BaseUrl = "https://api.nexavoxa.com", // default: NEXAVOXA_BASE_URL, then this
    Timeout = TimeSpan.FromSeconds(60), // per attempt
    MaxRetries = 2,
    DefaultHeaders = new Dictionary<string, string> { ["X-My-App"] = "reminders/1.4" }, // sent on every request
});

Console.WriteLine(client.IsSandbox); // true for a sandbox key (nxa_test_...); live keys start with plain nxa_
```

Each API key is pinned to the API version that was current when it was made. To choose one for
every request, send it in `DefaultHeaders` as `["X-NexaVoxa-Version"] = "2026-09-01"` (or per
request in `ExtraHeaders`); see
[Versions and changes](https://nexavoxa.com/help/integrations/platforms/versions).

`BaseUrl` must be `https://` (`http://` is allowed only for `localhost`, `127.0.0.1` and `[::1]`),
with no user name or password in it: `https://user:password@host` is an `ArgumentException` whose
message does not repeat the address.
To send requests through your own `HttpClient` (a proxy, a handler of your own), pass it as the
second argument: `new NexaVoxaClient(options, httpClient)`. The client sends absolute URLs and
keeps its own timeout, so give the `HttpClient` an infinite `Timeout`; it is not disposed with the
client. Without one, the client makes its own and disposes it in `Dispose`. On .NET Framework that
one opens up to 100 connections to the API at once (the platform's default is 2, which makes
concurrent requests queue); give your own `HttpClientHandler` a `MaxConnectionsPerServer` too.

The client keeps the key out of logs: `client.ToString()` shows only its kind (`nxa_test_...` or
`nxa_...`), never any of its secret characters, and the key is not exposed by any property.
Response objects do the same for the secrets they carry: `ToString()` shows
`WebhookEndpoint.Secret` and `PhoneNumber.InboundConfigSecret` as `whsec_...`,
`WebCallKey.PublicKey` as `pk_...`, `WebCall.Token` and
`WebCallKey.TurnstileSecret` as `***`, and `CallRecording.Url` (a signed link) without its query.
The properties themselves hold the whole value.

### Per-request options

Every method takes a `RequestOptions` argument, then a `CancellationToken`:

```csharp
await client.Calls.CreateAsync(body, new RequestOptions
{
    IdempotencyKey = "reminder-job-981", // POST and PATCH only
    Timeout = TimeSpan.FromSeconds(10),
    MaxRetries = 0,
    ExtraHeaders = new Dictionary<string, string> { ["X-Trace-Id"] = "abc" },
    ExtraQuery = new Dictionary<string, object?> { ["beta"] = true }, // parameters this version does not know
    ExtraBody = new Dictionary<string, object?> { ["new_field"] = 1 }, // fields this version does not know
}, cancellationToken);
```

### The HTTP response

Every returned object has `Response`, with the HTTP status, headers and request id. Deletes
return the `ApiResponse` itself:

```csharp
var agent = await client.Agents.GetAsync(42);
Console.WriteLine(agent.Response!.StatusCode); // 200
Console.WriteLine(agent.Response.RequestId); // req_...
Console.WriteLine(agent.Response.Headers["Content-Type"]); // headers by name, in any letter case

var deleted = await client.Agents.DeleteAsync(42); // ApiResponse, 204
```

### Apps you ship

Never put an API key in an app you give to other people (a Blazor WebAssembly page, a desktop or
mobile app): anyone could read it. Keep the key on your server, and start browser calls from there
with `Calls.CreateWebAsync`, handing the page only the call's `Url` and `Token`.

## Operations

Every public operation of the API and the method that calls it. Every method ends with
`(..., RequestOptions? options = null, CancellationToken cancellationToken = default)`.

| Operation | Method |
| --- | --- |
| `POST /v1/agents` | `client.Agents.CreateAsync(body?)` |
| `GET /v1/agents` | `client.Agents.ListAsync(query?)` (pages) |
| `GET /v1/agents/templates` | `client.Agents.ListTemplatesAsync()` |
| `GET /v1/agents/options` | `client.Agents.GetOptionsAsync()` |
| `GET /v1/agents/{agent_id}` | `client.Agents.GetAsync(agentId)` |
| `PATCH /v1/agents/{agent_id}` | `client.Agents.UpdateAsync(agentId, body)` |
| `DELETE /v1/agents/{agent_id}` | `client.Agents.DeleteAsync(agentId)` |
| `POST /v1/agents/{agent_id}/web-keys` | `client.Agents.WebKeys.CreateAsync(agentId, body)` |
| `GET /v1/agents/{agent_id}/web-keys` | `client.Agents.WebKeys.ListAsync(agentId)` |
| `PATCH /v1/agents/{agent_id}/web-keys/{key_id}` | `client.Agents.WebKeys.UpdateAsync(agentId, keyId, body)` |
| `DELETE /v1/agents/{agent_id}/web-keys/{key_id}` | `client.Agents.WebKeys.DeleteAsync(agentId, keyId)` |
| `POST /v1/calls` | `client.Calls.CreateAsync(body)` |
| `GET /v1/calls` | `client.Calls.ListAsync(query?)` (pages) |
| `GET /v1/calls/{call_id}` | `client.Calls.GetAsync(callId)` |
| `DELETE /v1/calls/{call_id}` | `client.Calls.EraseAsync(callId)` |
| `GET /v1/calls/{call_id}/recording` | `client.Calls.GetRecordingAsync(callId)` |
| `PATCH /v1/calls/{call_id}/outcome` | `client.Calls.SetOutcomeAsync(callId, body)` |
| `POST /v1/calls/web` | `client.Calls.CreateWebAsync(body)` |
| `POST /v1/calls/web/browser` | `client.Calls.CreateBrowserAsync(body)` (publishable key, no API key) |
| `GET /v1/calls/{call_id}/events` | `client.Calls.StreamEventsAsync(callId, lastEventId?)` (an event stream) |
| `POST /v1/calls/{call_id}/end` | `client.Calls.EndAsync(callId)` |
| `POST /v1/calls/{call_id}/mute` | `client.Calls.MuteAsync(callId, body?)` |
| `POST /v1/calls/{call_id}/unmute` | `client.Calls.UnmuteAsync(callId, body?)` |
| `POST /v1/calls/{call_id}/say` | `client.Calls.SayAsync(callId, body)` |
| `POST /v1/calls/{call_id}/transfer` | `client.Calls.TransferAsync(callId, body)` |
| `POST /v1/campaigns` | `client.Campaigns.CreateAsync(body)` |
| `GET /v1/campaigns` | `client.Campaigns.ListAsync(query?)` (pages) |
| `GET /v1/campaigns/{campaign_id}` | `client.Campaigns.GetAsync(campaignId)` |
| `DELETE /v1/campaigns/{campaign_id}` | `client.Campaigns.DeleteAsync(campaignId)` |
| `POST /v1/campaigns/{campaign_id}/start` | `client.Campaigns.StartAsync(campaignId)` |
| `POST /v1/campaigns/{campaign_id}/pause` | `client.Campaigns.PauseAsync(campaignId)` |
| `POST /v1/campaigns/{campaign_id}/resume` | `client.Campaigns.ResumeAsync(campaignId)` |
| `POST /v1/campaigns/{campaign_id}/cancel` | `client.Campaigns.CancelAsync(campaignId)` |
| `GET /v1/campaigns/{campaign_id}/results` | `client.Campaigns.ListResultsAsync(campaignId, query?)` (pages) |
| `GET /v1/phone-numbers` | `client.PhoneNumbers.ListAsync()` |
| `POST /v1/phone-numbers` | `client.PhoneNumbers.RegisterAsync(body)` |
| `GET /v1/phone-numbers/available` | `client.PhoneNumbers.SearchAvailableAsync(query?)` |
| `POST /v1/phone-numbers/purchase` | `client.PhoneNumbers.PurchaseAsync(body)` |
| `POST /v1/phone-numbers/{number_id}/assign` | `client.PhoneNumbers.AssignAsync(numberId, body)` |
| `GET /v1/phone-numbers/replies` | `client.PhoneNumbers.GetReplyStatusAsync(numbers)` |
| `POST /v1/phone-numbers/{number_id}/enable-replies` | `client.PhoneNumbers.EnableRepliesAsync(numberId)` |
| `GET /v1/phone-numbers/{number_id}` | `client.PhoneNumbers.GetAsync(numberId)` |
| `PATCH /v1/phone-numbers/{number_id}` | `client.PhoneNumbers.UpdateAsync(numberId, body)` |
| `DELETE /v1/phone-numbers/{number_id}` | `client.PhoneNumbers.DeleteAsync(numberId)` |
| `POST /v1/phone-numbers/{number_id}/unassign` | `client.PhoneNumbers.UnassignAsync(numberId)` |
| `POST /v1/phone-numbers/{number_id}/inbound-config/rotate-secret` | `client.PhoneNumbers.RotateInboundConfigSecretAsync(numberId)` |
| `POST /v1/phone-numbers/{number_id}/inbound-config/test` | `client.PhoneNumbers.TestInboundConfigAsync(numberId, body?)` |
| `GET /v1/sip-trunks` | `client.SipTrunks.ListAsync()` |
| `POST /v1/sip-trunks` | `client.SipTrunks.CreateAsync(body)` |
| `GET /v1/sip-trunks/{trunk_id}` | `client.SipTrunks.GetAsync(trunkId)` |
| `DELETE /v1/sip-trunks/{trunk_id}` | `client.SipTrunks.DeleteAsync(trunkId)` |
| `GET /v1/contacts` | `client.Contacts.ListAsync(query?)` (pages) |
| `POST /v1/contacts` | `client.Contacts.CreateAsync(body)` |
| `GET /v1/contacts/{contact_id}` | `client.Contacts.GetAsync(contactId)` |
| `PATCH /v1/contacts/{contact_id}` | `client.Contacts.UpdateAsync(contactId, body)` |
| `DELETE /v1/contacts/{contact_id}` | `client.Contacts.DeleteAsync(contactId)` |
| `GET /v1/messages` | `client.Messages.ListAsync(query?)` (pages) |
| `POST /v1/messages` | `client.Messages.SendAsync(body)` |
| `GET /v1/messages/opt-out-status` | `client.Messages.GetOptOutStatusAsync(number)` |
| `GET /v1/messages/{message_id}` | `client.Messages.GetAsync(messageId)` |
| `GET /v1/conversations` | `client.Conversations.ListAsync(query?)` (pages) |
| `GET /v1/conversations/{conversation_id}` | `client.Conversations.GetAsync(conversationId, query?)` (its items page: `ListItemsAutoPagingAsync`) |
| `POST /v1/conversations/{conversation_id}/read` | `client.Conversations.MarkReadAsync(conversationId, body?)` |
| `POST /v1/conversations/{conversation_id}/reply` | `client.Conversations.ReplyAsync(conversationId, body)` |
| `POST /v1/knowledge-bases` | `client.KnowledgeBases.CreateAsync(body)` |
| `GET /v1/knowledge-bases` | `client.KnowledgeBases.ListAsync(query?)` (pages) |
| `GET /v1/knowledge-bases/{kb_id}` | `client.KnowledgeBases.GetAsync(kbId)` |
| `DELETE /v1/knowledge-bases/{kb_id}` | `client.KnowledgeBases.DeleteAsync(kbId)` |
| `GET /v1/knowledge-bases/{kb_id}/documents` | `client.KnowledgeBases.Documents.ListAsync(kbId, query?)` (pages) |
| `POST /v1/knowledge-bases/{kb_id}/documents` | `client.KnowledgeBases.Documents.AddAsync(kbId, body)` |
| `POST /v1/knowledge-bases/{kb_id}/documents/upload` | `client.KnowledgeBases.Documents.UploadAsync(kbId, file, fields?)` |
| `GET /v1/knowledge-bases/{kb_id}/documents/{doc_id}` | `client.KnowledgeBases.Documents.GetAsync(kbId, docId)` |
| `DELETE /v1/knowledge-bases/{kb_id}/documents/{doc_id}` | `client.KnowledgeBases.Documents.DeleteAsync(kbId, docId)` |
| `GET /v1/webhook-endpoints` | `client.Webhooks.ListAsync()` |
| `POST /v1/webhook-endpoints` | `client.Webhooks.CreateAsync(body)` |
| `PATCH /v1/webhook-endpoints/{endpoint_id}` | `client.Webhooks.UpdateAsync(endpointId, body)` |
| `DELETE /v1/webhook-endpoints/{endpoint_id}` | `client.Webhooks.DeleteAsync(endpointId)` |
| `POST /v1/webhook-endpoints/{endpoint_id}/rotate-secret` | `client.Webhooks.RotateSecretAsync(endpointId)` |
| `POST /v1/webhook-endpoints/{endpoint_id}/test` | `client.Webhooks.TestAsync(endpointId, query?)` |
| `GET /v1/webhook-endpoints/events` | `client.Webhooks.ListEventTypesAsync()` |
| `GET /v1/webhook-endpoints/{endpoint_id}/deliveries` | `client.Webhooks.ListDeliveriesAsync(endpointId, query?)` (pages) |
| `POST /v1/webhook-endpoints/{endpoint_id}/deliveries/{delivery_id}/retry` | `client.Webhooks.RetryDeliveryAsync(endpointId, deliveryId)` |
| `GET /v1/billing/balance` | `client.Billing.GetBalanceAsync()` |
| `GET /v1/billing/usage` | `client.Billing.GetUsageAsync(query?)` |
| `POST /v1/billing/top-up-links` | `client.Billing.CreateTopUpLinkAsync(body)` |

Each paged list also has an `...AutoPagingAsync` method with the same arguments, returning
`IAsyncEnumerable<T>`. Not in this library: `POST /v1/mcp`, for AI assistants (see the
[MCP guide](https://nexavoxa.com/help/integrations/platforms/mcp)).

## Types

Request and response types are in `NexaVoxa.Models`:

```csharp
using NexaVoxa.Models; // Agent, Call, CallCreateParams, Campaign, WebhookEvent, ...
```

Responses are immutable records. They list the fields the API documents, and keep any field the
API adds later in `AdditionalProperties` (a `JsonElement` per field name), so nothing is lost.
Times are `DateTimeOffset?` (a time the API sends without an offset is read as UTC). A time
string this version cannot read is `null` rather than an error, so one odd value never fails a
whole object or page (the Python and Node.js libraries keep times as strings). Fields whose
values form a set are strings, with the known values as constants: `CallStatus`, `CallDirection`,
`CallOutcomes`, `CallEventType`, `MuteTarget`, `ContactStatus`, `MessageChannel`,
`MessageDirection`, `MessageStatus`, `ConversationItemType`, `DocumentStatus`,
`WebhookDeliveryStatus`, `GreetingMode`, `RedactionMode` and `UsageGroupBy`.

## Versioning

This is version 0.2.0. It follows [semantic versioning](https://semver.org):
while the version is 0.x, a minor release (0.3.0) may change the library's interface, and patch
releases (0.2.1) only fix things. The assembly version changes only with a minor release while
the version is 0.x, and only with a major release from 1.0 (0.2.0 and 0.2.1 are both assembly
version 0.2.0.0), so a patch release needs no binding redirect. Changes are listed in [CHANGELOG.md](https://github.com/villaextech/nexavoxa-sdk-dotnet/blob/main/CHANGELOG.md).

## License

MIT
