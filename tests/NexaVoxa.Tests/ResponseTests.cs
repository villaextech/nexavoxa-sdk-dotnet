using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>Reading answers: errors by status, objects, unknown fields, nulls and times.</summary>
public class ResponseTests
{
    [Theory]
    [InlineData(400, typeof(BadRequestException))]
    [InlineData(401, typeof(AuthenticationException))]
    [InlineData(402, typeof(InsufficientBalanceException))]
    [InlineData(403, typeof(PermissionDeniedException))]
    [InlineData(404, typeof(NotFoundException))]
    [InlineData(409, typeof(ConflictException))]
    [InlineData(422, typeof(UnprocessableEntityException))]
    [InlineData(429, typeof(RateLimitException))]
    [InlineData(500, typeof(InternalServerException))]
    [InlineData(501, typeof(InternalServerException))]
    [InlineData(503, typeof(InternalServerException))]
    [InlineData(418, typeof(ApiException))]
    [InlineData(302, typeof(ApiException))]
    public async Task Each_status_has_its_exception(int status, Type expected)
    {
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(status, "some_code", "Something.", "req_9")));
        var error = await Assert.ThrowsAnyAsync<ApiException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal(expected, error.GetType());
        Assert.Equal(status, error.StatusCode);
        Assert.Equal("some_code", error.Code);
        Assert.Equal("Something.", error.ApiMessage);
        Assert.Equal("req_9", error.RequestId);
        Assert.IsAssignableFrom<NexaVoxaException>(error);
    }

    [Fact]
    public async Task A_validation_error_lists_each_field_and_formats_like_python()
    {
        using var t = new TestClient();
        t.Handler.Json(
            422,
            "{\"error\":{\"code\":\"validation_error\",\"message\":\"Field required\",\"request_id\":\"req_2\","
            + "\"errors\":[{\"field\":\"to\",\"message\":\"Field required\"},{\"field\":\"contacts.3.to\",\"message\":\"Bad number\"},"
            + "{\"name\":\"first_name\"},{\"agent_id\":42},\"not an object\"]}}",
            ("X-Request-Id", "req_header"));
        var error = await Assert.ThrowsAsync<UnprocessableEntityException>(() => t.Client.Calls.CreateAsync(RetryTests.NewCall()));
        Assert.Equal("[422 validation_error] Field required (request_id: req_2)", error.Message);
        Assert.Equal("req_2", error.RequestId);
        Assert.Equal(4, error.Errors.Count);
        Assert.Equal("to", error.Errors[0].Field);
        Assert.Equal("Field required", error.Errors[0].Message);
        Assert.Equal("contacts.3.to: Bad number", error.Errors[1].ToString());
        Assert.Equal("first_name", error.Errors[2].Name);
        Assert.Equal(42, error.Errors[3].AgentId);
        Assert.Equal(JsonValueKind.Object, error.Body!.Value.ValueKind);
        Assert.Contains("validation_error", error.RawBody, StringComparison.Ordinal);
        Assert.Equal("req_header", error.Headers["x-request-id"]);
    }

    [Fact]
    public async Task A_proxy_page_becomes_a_short_text_message()
    {
        using var t = new TestClient();
        var html = "<html><head><style>body{color:red}</style><script>var x = '<b>';</script></head>"
            + "<body><h1>502 Bad Gateway</h1><p>nginx &amp; friends</p>" + new string('z', 400) + "</body></html>";
        t.Handler.Text(502, html, "text/html", ("X-Request-Id", "req_proxy"));

        // A 502 on a write is raised, not retried.
        var error = await Assert.ThrowsAsync<InternalServerException>(() => t.Client.Calls.CreateAsync(RetryTests.NewCall()));
        Assert.Single(t.Requests);
        Assert.Null(error.Code);
        Assert.Null(error.Body);
        Assert.Equal("req_proxy", error.RequestId);
        Assert.StartsWith("HTTP 502: 502 Bad Gateway nginx & friends zzz", error.ApiMessage, StringComparison.Ordinal);
        Assert.Equal("HTTP 502: ".Length + 200, error.ApiMessage.Length);
        Assert.Equal($"[502] {error.ApiMessage} (request_id: req_proxy)", error.Message);
        Assert.Equal(html, error.RawBody);
    }

    [Theory]
    [InlineData("<script")]
    [InlineData("<style ")]
    [InlineData("<")]
    public async Task A_huge_page_built_to_slow_the_patterns_is_read_fast(string unit)
    {
        // About 1 MB of tags that never close: without the 16 KB cut and the timeouts, the
        // script/style pattern is quadratic.
        var count = (1024 * 1024) / unit.Length;
        var page = new System.Text.StringBuilder(unit.Length * count);
        for (var i = 0; i < count; i++)
        {
            page.Append(unit);
        }

        var html = page.ToString();
        using var t = new TestClient();
        t.Handler.Text(502, html, "text/html");
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var error = await Assert.ThrowsAsync<InternalServerException>(() => t.Client.Calls.CreateAsync(RetryTests.NewCall()));
        watch.Stop();

        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(2), $"took {watch.Elapsed}");
        Assert.StartsWith("HTTP 502", error.ApiMessage, StringComparison.Ordinal);
        Assert.True(error.ApiMessage.Length <= "HTTP 502: ".Length + 200);
        Assert.Equal(html, error.RawBody); // the whole body is still there
    }

    [Fact]
    public void Only_the_start_of_a_long_page_is_read()
    {
        var text = "<p>first</p>" + new string(' ', 20 * 1024) + "<p>after 16 KB</p>";
        Assert.Equal("HTTP 500: first", NexaVoxaClient.TextMessage(500, text));

        // A cut never leaves half of a surrogate pair.
        var emoji = new string('a', (16 * 1024) - 1) + "\U0001F600";
        var message = NexaVoxaClient.TextMessage(500, emoji);
        Assert.False(char.IsHighSurrogate(message[message.Length - 1]));
    }

    [Fact]
    public async Task An_empty_error_body_is_just_the_status()
    {
        using var t = new TestClient();
        t.Handler.Empty(404);
        var error = await Assert.ThrowsAsync<NotFoundException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("HTTP 404", error.ApiMessage);
        Assert.Equal("[404] HTTP 404", error.Message);
    }

    [Fact]
    public async Task A_detail_string_is_the_message_when_there_is_no_envelope()
    {
        using var t = new TestClient();
        t.Handler.Json(404, "{\"detail\":\"Not Found\"}");
        var error = await Assert.ThrowsAsync<NotFoundException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("Not Found", error.ApiMessage);
        Assert.Null(error.Code);
        Assert.Null(error.RequestId);
        Assert.Empty(error.Errors);
    }

    [Fact]
    public async Task The_request_id_falls_back_to_the_header()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) =>
        {
            var response = Responses.Error(403, "insufficient_scope", "Needs calls:write.", requestId: null);
            response.Headers.TryAddWithoutValidation("X-Request-Id", "req_h");
            return Task.FromResult(response);
        });
        var error = await Assert.ThrowsAsync<PermissionDeniedException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("req_h", error.RequestId);
        Assert.Equal("[403 insufficient_scope] Needs calls:write. (request_id: req_h)", error.Message);
    }

    [Fact]
    public async Task The_api_key_never_shows_in_errors()
    {
        using var t = new TestClient(o => o.MaxRetries = 0);
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(401, "unauthorized", "Bad key.")));
        var error = await Assert.ThrowsAsync<AuthenticationException>(() => t.Client.Agents.GetAsync(1));
        Assert.DoesNotContain(TestClient.ApiKey, error.ToString(), StringComparison.Ordinal);
        Assert.DoesNotContain(TestClient.ApiKey, string.Join(";", error.Headers.Values), StringComparison.Ordinal);
        Assert.DoesNotContain(TestClient.ApiKey, t.Client.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Unknown_fields_are_kept_and_unknown_values_pass()
    {
        using var t = new TestClient();
        t.Handler.Json(
            200,
            "{\"id\":\"call_1\",\"object\":\"call\",\"status\":\"teleported\",\"brand_new\":{\"x\":[1,2]},"
            + "\"outcome\":{\"value\":\"booked\",\"future\":true},\"cost_cents\":12.5,\"duration_secs\":61.25}",
            ("X-Request-Id", "req_ok"),
            ("Idempotent-Replayed", "true"));
        var call = await t.Client.Calls.CreateAsync(RetryTests.NewCall());
        Assert.Equal("call_1", call.Id);
        Assert.Equal("teleported", call.Status);
        Assert.Equal("[1,2]", call.AdditionalProperties!["brand_new"].GetProperty("x").GetRawText());
        Assert.True(call.Outcome!.AdditionalProperties!["future"].GetBoolean());
        Assert.Equal(12.5m, call.CostCents);
        Assert.Equal(61.25, call.DurationSecs);
        Assert.Equal("req_ok", call.Response!.RequestId);
        Assert.True(call.Response.IdempotentReplayed);
        Assert.Equal(200, call.Response.StatusCode);
        Assert.Null(call.Outcome.Response);
    }

    [Fact]
    public async Task Missing_and_null_fields_are_both_null()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"call_1\",\"summary\":null}");
        var call = await t.Client.Calls.GetAsync("call_1");
        Assert.Null(call.Summary);
        Assert.Null(call.Status);
        Assert.Null(call.Transcript);
        Assert.Null(call.AdditionalProperties);
    }

    [Fact]
    public async Task Times_without_an_offset_are_utc()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"call_1\",\"created_at\":\"2026-12-02T15:02:52.881907\",\"started_at\":\"2026-12-02T20:02:52+05:00\"}");
        var call = await t.Client.Calls.GetAsync("call_1");
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 15, 2, 52, TimeSpan.Zero).AddTicks(8819070), call.CreatedAt);
        Assert.Equal(TimeSpan.Zero, call.CreatedAt!.Value.Offset);
        Assert.Equal(TimeSpan.FromHours(5), call.StartedAt!.Value.Offset);
        Assert.Equal(call.CreatedAt.Value.UtcDateTime.AddTicks(-8819070), call.StartedAt.Value.UtcDateTime);
    }

    [Theory]
    [InlineData("yesterday-ish")]
    [InlineData("")]
    [InlineData("2026-13-45T99:00:00Z")]
    public async Task A_time_that_cannot_be_read_is_null_not_an_error(string text)
    {
        // Python and Node.js keep times as strings, so an odd one never breaks them either.
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"call_1\",\"created_at\":\"" + text + "\",\"started_at\":\"2026-12-02T20:02:52Z\",\"status\":\"completed\"}");
        var call = await t.Client.Calls.GetAsync("call_1");
        Assert.Null(call.CreatedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 2, 20, 2, 52, TimeSpan.Zero), call.StartedAt);
        Assert.Equal("completed", call.Status);

        // Nor does it fail a page.
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"id\":\"call_1\",\"created_at\":\"" + text + "\"},{\"id\":\"call_2\",\"created_at\":\"2026-12-02T15:00:00Z\"}],\"has_more\":false}");
        var page = await t.Client.Calls.ListAsync();
        Assert.Equal(2, page.Data.Count);
        Assert.Null(page.Data[0].CreatedAt);
        Assert.NotNull(page.Data[1].CreatedAt);
    }

    [Fact]
    public async Task ToString_never_shows_a_secret()
    {
        const string WebhookSecret = "whsec_SECRETwebhookVALUE0123456789";
        const string JoinToken = "eyJhbGciOiJIUzI1NiJ9.SECRETjoinTOKEN.signature";
        const string PublicKey = "pk_SECRETpublishableKEY";
        const string Turnstile = "0x4AAAAAAASECRETturnstile";
        const string Signed = "https://files.example/rec/call_1.ogg?X-Amz-Signature=SECRETsig&X-Amz-Expires=300";
        const string InboundSecret = "whsec_SECRETinboundCONFIG0123456789";

        using var t = new TestClient();
        t.Handler
            .Json(201, "{\"id\":\"whep_1\",\"url\":\"https://h.example/hook\",\"events\":[\"*\"],\"active\":true,\"secret\":\"" + WebhookSecret + "\"}")
            .Json(201, "{\"id\":\"call_3\",\"direction\":\"web\",\"url\":\"wss://lk.example\",\"token\":\"" + JoinToken + "\",\"room_name\":\"room_1\"}")
            .Json(201, "{\"id\":2,\"name\":\"site\",\"public_key\":\"" + PublicKey + "\",\"turnstile_site_key\":\"0x4site\",\"turnstile_secret\":\"" + Turnstile + "\"}")
            .Json(200, "{\"call_id\":\"call_1\",\"url\":\"" + Signed + "\",\"content_type\":\"audio/ogg\"}")
            .Json(200, "{\"id\":\"ST_1\",\"numbers\":[\"+14155550100\"],\"inbound_config_url\":\"https://h.example/in\",\"inbound_config_secret\":\"" + InboundSecret + "\"}");

        var endpoint = await t.Client.Webhooks.CreateAsync(new WebhookEndpointCreateParams { Url = "https://h.example/hook", Events = new[] { "*" } });
        var call = await t.Client.Calls.CreateBrowserAsync(new BrowserCallCreateParams { PublicKey = "pk_1" });
        var key = await t.Client.Agents.WebKeys.CreateAsync(1, new WebCallKeyCreateParams { AllowedOrigins = new[] { "https://a.example" } });
        var recording = await t.Client.Calls.GetRecordingAsync("call_1");
        var number = await t.Client.PhoneNumbers.RotateInboundConfigSecretAsync("ST_1");

        // The properties keep the whole value; only the printed text is masked.
        Assert.Equal(WebhookSecret, endpoint.Secret);
        Assert.Equal(JoinToken, call.Token);
        Assert.Equal(PublicKey, key.PublicKey);
        Assert.Equal(Turnstile, key.TurnstileSecret);
        Assert.Equal(Signed, recording.Url);
        Assert.Equal(InboundSecret, number.InboundConfigSecret);

        var models = new NexaVoxaModel[] { endpoint, call, key, recording, number };
        foreach (var model in models)
        {
            var text = model.ToString();
            Assert.DoesNotContain("SECRET", text, StringComparison.Ordinal);
            Assert.StartsWith(model.GetType().Name + " { ", text, StringComparison.Ordinal);

            // Every field is still printed, in order (the masking records print their own).
            var at = 0;
            foreach (var property in model.GetType().GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly))
            {
                var next = text.IndexOf(" " + property.Name + " = ", at, StringComparison.Ordinal);
                Assert.True(next > at, $"{model.GetType().Name}.{property.Name} is not printed in order: {text}");
                at = next;
            }
        }

        Assert.Contains("Secret = whsec_...", endpoint.ToString(), StringComparison.Ordinal);
        Assert.Contains(", Url = https://h.example/hook,", endpoint.ToString(), StringComparison.Ordinal);
        Assert.Contains("Token = ***", call.ToString(), StringComparison.Ordinal);
        Assert.Contains("PublicKey = pk_...", key.ToString(), StringComparison.Ordinal);
        Assert.Contains("TurnstileSecret = ***", key.ToString(), StringComparison.Ordinal);
        Assert.Contains("TurnstileSiteKey = 0x4site", key.ToString(), StringComparison.Ordinal);
        Assert.Contains("Url = https://files.example/rec/call_1.ogg?...", recording.ToString(), StringComparison.Ordinal);
        Assert.Contains("InboundConfigSecret = whsec_...", number.ToString(), StringComparison.Ordinal);
        Assert.Contains("InboundConfigUrl = https://h.example/in,", number.ToString(), StringComparison.Ordinal);

        // Null and empty stay as they are.
        Assert.Contains("Secret =  }", new WebhookEndpoint { Id = "whep_2" }.ToString(), StringComparison.Ordinal);

        // Only a known prefix is shown: the random part of a token can hold "_" too.
        Assert.Contains("Token = ***,", new WebCall { Id = "call_4", Token = "ab_SECRETrest" }.ToString(), StringComparison.Ordinal);
        Assert.Contains("Secret = ***", new WebhookEndpoint { Id = "whep_3", Secret = "whsec_" }.ToString(), StringComparison.Ordinal);
        Assert.Contains("PublicKey = pk_live_...", new WebCallKey { Id = 3, PublicKey = "pk_live_SECRET" }.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void Every_field_named_like_a_secret_is_masked()
    {
        // A new field that holds a secret must be masked in its record's PrintMembers (and added
        // here); one that only looks like it is listed as not secret.
        var masked = new[] { "PhoneNumber.InboundConfigSecret", "WebCall.Token", "WebCallKey.PublicKey", "WebCallKey.TurnstileSecret", "WebhookEndpoint.Secret" };
        var notSecret = new HashSet<string>
        {
            "AgentCaptureField.Key", // the name of a captured value
            "SipTrunk.HasPassword", // whether a password is set, never the password
            "WebCallKey.TurnstileSiteKey", // public: it is in the website's page
        };
        var found = typeof(NexaVoxaModel).Assembly.GetTypes()
            .Where(type => typeof(NexaVoxaModel).IsAssignableFrom(type))
            .SelectMany(type => type.GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.DeclaredOnly)
                .Select(property => type.Name + "." + property.Name))
            .Where(name => System.Text.RegularExpressions.Regex.IsMatch(name, @"(Secret|Token|Key|Password|Signature|Credential)s?$"))
            .Where(name => !notSecret.Contains(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
        Assert.Equal(masked, found);
    }

    [Fact]
    public void Every_time_field_is_nullable()
    {
        // The lenient converter reads DateTimeOffset? only; a plain DateTimeOffset field would
        // bypass it.
        var plain = typeof(NexaVoxaClient).Assembly.GetTypes()
            .Where(type => type.Namespace == "NexaVoxa.Models")
            .SelectMany(type => type.GetProperties())
            .Where(property => property.PropertyType == typeof(DateTimeOffset) || property.PropertyType == typeof(DateTime))
            .Select(property => property.DeclaringType!.Name + "." + property.Name)
            .ToList();
        Assert.Equal(new List<string>(), plain);
    }

    [Theory]
    [InlineData("{\"id\":\"call_1\",\"created_at\":5}", "$.created_at")]
    [InlineData("{\"id\":\"call_1\",\"duration_secs\":\"long\"}", "$.duration_secs")]
    [InlineData("{\"id\":null}", "The required field 'id' is null.")]
    [InlineData("{\"object\":\"call\"}", "id")]
    [InlineData("{\"id\":7}", "$.id")]
    public async Task A_body_that_does_not_match_the_model_is_a_validation_error(string json, string expected)
    {
        using var t = new TestClient();
        t.Handler.Json(200, json, ("X-Request-Id", "req_v"));
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Calls.GetAsync("call_1"));
        Assert.StartsWith("The answer to GET /v1/calls/call_1 does not match Call (", error.ApiMessage, StringComparison.Ordinal);
        Assert.EndsWith("). Upgrade the library, or report it with the request id.", error.ApiMessage, StringComparison.Ordinal);
        Assert.Contains(expected, error.ApiMessage, StringComparison.Ordinal);
        Assert.Equal($"[200] {error.ApiMessage} (request_id: req_v)", error.Message);
        Assert.Equal(200, error.StatusCode);
        Assert.NotNull(error.Body);
        Assert.IsAssignableFrom<JsonException>(error.InnerException);
    }

    [Fact]
    public async Task A_number_id_must_be_a_number()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"id\":\"one\"}");
        var error = await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.GetAsync(1));
        Assert.Contains("does not match Agent ($.id: ", error.ApiMessage, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_success_that_is_not_json_or_not_an_object_is_a_validation_error()
    {
        using var t = new TestClient();
        t.Handler.Text(200, "<html>maintenance</html>", "text/html").Json(200, "[1,2]").Json(200, "null");
        var notJson = await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("The API answered 200 with a body that is not JSON (Content-Type: 'text/html').", notJson.ApiMessage);
        Assert.Null(notJson.Body);
        Assert.Equal("<html>maintenance</html>", notJson.RawBody);

        var array = await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("Expected a JSON object from /v1/agents/1, got array.", array.ApiMessage);

        var nothing = await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.Agents.GetAsync(1));
        Assert.Equal("Expected a JSON object from /v1/agents/1, got null.", nothing.ApiMessage);
    }

    [Fact]
    public async Task A_delete_returns_the_response()
    {
        using var t = new TestClient();
        t.Handler.Empty(204, ("X-Request-Id", "req_del"));
        var response = await t.Client.Agents.DeleteAsync(3);
        Assert.Equal(204, response.StatusCode);
        Assert.Equal("req_del", response.RequestId);
        Assert.False(response.IdempotentReplayed);
        Assert.Equal("DELETE", t.Single.Method);
    }

    [Fact]
    public async Task Whole_lists_are_indexable_and_enumerable()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":[{\"event\":\"call.ended\"},{\"event\":\"call.started\"}],\"wildcard\":\"*\"}");
        var types = await t.Client.Webhooks.ListEventTypesAsync();
        Assert.Equal(2, types.Count);
        Assert.Equal("call.started", types[1].Event);
        Assert.Equal("*", types.Wildcard);
        var seen = new System.Collections.Generic.List<string>();
        foreach (var type in types)
        {
            seen.Add(type.Event);
        }

        Assert.Equal(new[] { "call.ended", "call.started" }, seen);
        Assert.Equal(types.Data.Select(x => x.Event), seen);
    }

    [Fact]
    public async Task A_whole_list_without_data_is_a_validation_error()
    {
        using var t = new TestClient();
        t.Handler.Json(200, "{\"object\":\"list\",\"data\":null}");
        await Assert.ThrowsAsync<ApiResponseValidationException>(() => t.Client.PhoneNumbers.ListAsync());
    }

    [Fact]
    public void Models_compare_by_their_fields_only()
    {
        var a = new AgentLlm { Provider = "openai", Model = "gpt" };
        var b = new AgentLlm { Provider = "openai", Model = "gpt" };
        Assert.Equal(a, b);
        Assert.Equal(a.GetHashCode(), b.GetHashCode());
        Assert.NotEqual(a, b with { Model = "other" });
        Assert.Equal("AgentLlm { Provider = openai, Model = gpt, Temperature =  }", a.ToString());
    }
}
