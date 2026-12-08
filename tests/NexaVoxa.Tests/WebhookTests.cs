using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Xunit;

namespace NexaVoxa.Tests;

public class WebhookTests
{
    private const string Secret = "whsec_unit_test_secret";
    private const long Now = 1796346603;
    private static readonly DateTimeOffset NowTime = DateTimeOffset.FromUnixTimeSeconds(Now);
    private static readonly byte[] Body = Encoding.UTF8.GetBytes(
        "{\"id\":\"whd_1\",\"object\":\"event\",\"event\":\"call.ended\",\"api_version\":\"2026-09-01\","
        + "\"created_at\":\"2026-12-02T15:02:52.881907+00:00\",\"data\":{\"id\":\"call_1\",\"to\":\"+14155550100\"}}");

    public static TheoryData<string> VectorNames()
    {
        var data = new TheoryData<string>();
        foreach (var vector in Vectors())
        {
            data.Add(vector.GetProperty("name").GetString()!);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(VectorNames))]
    public void The_shared_vectors_verify_as_the_api_does(string name)
    {
        var vector = Vectors().Single(v => v.GetProperty("name").GetString() == name);
        var body = Convert.FromBase64String(vector.GetProperty("body_base64").GetString()!);
        var header = vector.GetProperty("header").GetString();
        var secret = vector.GetProperty("secret").GetString()!;
        var now = DateTimeOffset.FromUnixTimeSeconds(vector.GetProperty("now").GetInt64());
        var tolerance = TimeSpan.FromSeconds(vector.GetProperty("tolerance").GetDouble());

        if (vector.GetProperty("valid").GetBoolean())
        {
            var evt = NexaVoxaWebhook.Verify(body, header, secret, tolerance, now);
            Assert.Equal("event", evt.Object);
            Assert.Equal("call.ended", evt.Event);
            Assert.NotNull(evt.Data);
        }
        else
        {
            Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(body, header, secret, tolerance, now));
        }
    }

    [Fact]
    public void The_vector_file_is_the_shared_one()
    {
        var names = Vectors().Select(v => v.GetProperty("name").GetString()).ToList();
        Assert.Equal(13, names.Count);
        Assert.Contains("valid_utf8_body", names);
        Assert.Contains("too_far_in_future", names);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(299, true)]
    [InlineData(-299, true)]
    [InlineData(300, true)]
    [InlineData(-300, true)]
    [InlineData(301, false)]
    [InlineData(-301, false)]
    public void The_tolerance_is_checked_both_ways(long offset, bool valid)
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now + offset);
        if (valid)
        {
            Assert.Equal("whd_1", NexaVoxaWebhook.Verify(Body, header, Secret, null, NowTime).Id);
        }
        else
        {
            var error = Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(Body, header, Secret, null, NowTime));
            Assert.Equal(
                "The delivery was signed 301 seconds from now, outside the 300-second tolerance: a replay, or this clock is wrong.",
                error.Message);
        }
    }

    [Fact]
    public void The_tolerance_is_fractional_seconds_and_zero_works()
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now);
        Assert.NotNull(NexaVoxaWebhook.Verify(Body, header, Secret, TimeSpan.Zero, NowTime));
        var error = Assert.Throws<WebhookVerificationException>(
            () => NexaVoxaWebhook.Verify(Body, header, Secret, TimeSpan.FromSeconds(0.25), NowTime.AddSeconds(0.5)));
        Assert.Equal(
            "The delivery was signed 0 seconds from now, outside the 0.25-second tolerance: a replay, or this clock is wrong.",
            error.Message);
    }

    [Fact]
    public void A_signature_is_hmac_sha256_of_the_timestamp_and_body()
    {
        Assert.Equal(
            "t=1796346603,v1=" + Hmac(Secret, "1796346603." + Encoding.UTF8.GetString(Body)),
            NexaVoxaWebhook.ComputeSignature(Body, Secret, Now));
        Assert.Equal(
            NexaVoxaWebhook.ComputeSignature(Body, Secret, Now),
            NexaVoxaWebhook.ComputeSignature(Encoding.UTF8.GetString(Body), Secret, Now));
    }

    [Fact]
    public void The_text_overload_and_the_client_method_agree()
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        Assert.Equal("whd_1", NexaVoxaWebhook.Verify(Encoding.UTF8.GetString(Body), header, Secret).Id);
        using var t = new TestClient();
        Assert.Equal("whd_1", t.Client.Webhooks.Verify(Body, header, Secret).Id);
        Assert.Equal("whd_1", t.Client.Webhooks.Verify(Encoding.UTF8.GetString(Body), header, Secret).Id);
        Assert.Empty(t.Requests);
    }

    [Fact]
    public void Headers_are_found_by_name_in_any_letter_case()
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
        var flat = new Dictionary<string, string> { ["Content-Type"] = "application/json", ["x-nexavoxa-signature"] = header };
        Assert.Equal("whd_1", NexaVoxaWebhook.Verify(Body, flat, Secret).Id);

        var multi = new List<KeyValuePair<string, IEnumerable<string>>>
        {
            new("X-NEXAVOXA-SIGNATURE", new[] { "t=1,v1=" + new string('0', 64), header.Substring(header.IndexOf("v1=", StringComparison.Ordinal)) + ",t=" + header.Substring(2, 10) }),
        };
        Assert.Equal("whd_1", NexaVoxaWebhook.Verify(Body, multi, Secret).Id);

        var missing = Assert.Throws<WebhookVerificationException>(
            () => NexaVoxaWebhook.Verify(Body, new Dictionary<string, string>(), Secret));
        Assert.Equal("No X-NexaVoxa-Signature header: this request was not sent by NexaVoxa.", missing.Message);
    }

    [Fact]
    public void Several_signatures_pass_when_one_matches()
    {
        var good = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now);
        var header = "t=" + Now + ",v1=" + new string('a', 64) + ", v1=" + good.Split(new[] { "v1=" }, StringSplitOptions.None)[1] + ",v0=zzz,junk";
        Assert.NotNull(NexaVoxaWebhook.Verify(Body, header, Secret, null, NowTime));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not a signature")]
    [InlineData("t=abc,v1=GOOD")]
    [InlineData("t=1796346603")]
    [InlineData("v1=GOOD")]
    [InlineData("t=1234567890123456,v1=GOOD")]
    [InlineData("t=-1796346603,v1=GOOD")]
    [InlineData("t=1796346603,v1=UPPER")]
    [InlineData("t=1796346603,v1=SHORT")]
    [InlineData("t=１７９６３４６６０３,v1=GOOD")]
    [InlineData("t=1796346603,v1=GOOD,é")]
    public void Malformed_headers_are_refused_before_comparing(string header)
    {
        var good = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now).Split(new[] { "v1=" }, StringSplitOptions.None)[1];
        header = header.Replace("GOOD", good).Replace("UPPER", good.ToUpperInvariant()).Replace("SHORT", good.Substring(1));
        var error = Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(Body, header, Secret, null, NowTime));
        Assert.Equal("Malformed X-NexaVoxa-Signature header: expected t=<unix seconds>,v1=<hex>.", error.Message);
    }

    [Fact]
    public void The_last_timestamp_wins()
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now);
        Assert.NotNull(NexaVoxaWebhook.Verify(Body, "t=5," + header, Secret, null, NowTime));
        Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(Body, header + ",t=5", Secret, null, NowTime));
    }

    [Fact]
    public void Wrong_secret_or_changed_body_do_not_match()
    {
        var header = NexaVoxaWebhook.ComputeSignature(Body, Secret, Now);
        var wrong = Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(Body, header, "whsec_other", null, NowTime));
        Assert.Equal("The signature does not match: wrong secret, or the body was changed.", wrong.Message);
        var changed = Body.Concat(new[] { (byte)' ' }).ToArray();
        Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(changed, header, Secret, null, NowTime));
    }

    [Fact]
    public void Arguments_are_checked_in_the_python_order()
    {
        var negative = Assert.Throws<WebhookVerificationException>(
            () => NexaVoxaWebhook.Verify(Body, (string?)null, string.Empty, TimeSpan.FromSeconds(-1), NowTime));
        Assert.Equal("tolerance must be a finite number of seconds, 0 or more.", negative.Message);

        var noSecret = Assert.Throws<WebhookVerificationException>(
            () => NexaVoxaWebhook.Verify(Body, (string?)null, string.Empty, null, NowTime));
        Assert.Equal("No webhook secret: pass the endpoint's whsec_... secret.", noSecret.Message);

        var noHeader = Assert.Throws<WebhookVerificationException>(
            () => NexaVoxaWebhook.Verify(Body, (string?)null, Secret, null, NowTime));
        Assert.Equal("No X-NexaVoxa-Signature header: this request was not sent by NexaVoxa.", noHeader.Message);
    }

    [Theory]
    [InlineData("not json", "The delivery body is not JSON.")]
    [InlineData("[1,2]", "The delivery body is not a JSON object.")]
    [InlineData("{\"created_at\":5}", "The delivery is signed, but its body is not a NexaVoxa event.")]
    [InlineData("{\"data\":[1]}", "The delivery is signed, but its body is not a NexaVoxa event.")]
    public void A_signed_body_must_be_an_event(string body, string message)
    {
        var bytes = Encoding.UTF8.GetBytes(body);
        var header = NexaVoxaWebhook.ComputeSignature(bytes, Secret, Now);
        var error = Assert.Throws<WebhookVerificationException>(() => NexaVoxaWebhook.Verify(bytes, header, Secret, null, NowTime));
        Assert.Equal(message, error.Message);
    }

    [Fact]
    public void An_event_keeps_fields_it_does_not_know()
    {
        var bytes = Encoding.UTF8.GetBytes("{\"event\":\"call.ended\",\"trace\":\"t1\",\"created_at\":\"2026-12-02T15:02:52\"}");
        var header = NexaVoxaWebhook.ComputeSignature(bytes, Secret, Now);
        var evt = NexaVoxaWebhook.Verify(bytes, header, Secret, null, NowTime);
        Assert.Equal("t1", evt.AdditionalProperties!["trace"].GetString());
        Assert.Equal(TimeSpan.Zero, evt.CreatedAt!.Value.Offset);
        Assert.Null(evt.Id);
    }

    private static List<JsonElement> Vectors()
    {
        using var document = JsonDocument.Parse(File.ReadAllText(Paths.File("fixtures/webhook-vectors.json")));
        return document.RootElement.GetProperty("vectors").EnumerateArray().Select(v => v.Clone()).ToList();
    }

    private static string Hmac(string secret, string message)
    {
        using var hmac = new System.Security.Cryptography.HMACSHA256(Encoding.UTF8.GetBytes(secret));
        return string.Concat(hmac.ComputeHash(Encoding.UTF8.GetBytes(message)).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public void The_compare_takes_the_same_time_whatever_differs()
    {
        // On .NET 5+ it is CryptographicOperations.FixedTimeEquals. The .NET Standard 2.0 build has
        // its own loop, which must be neither inlined nor optimized (as that method is), or the JIT
        // could stop it at the first difference.
        var method = typeof(NexaVoxaWebhook).GetMethod("FixedTimeEquals", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
#if NETFRAMEWORK
        var flags = method.MethodImplementationFlags;
        Assert.True((flags & System.Reflection.MethodImplAttributes.NoInlining) != 0, flags.ToString());
        Assert.True((flags & System.Reflection.MethodImplAttributes.NoOptimization) != 0, flags.ToString());
#endif
        Assert.True((bool)method.Invoke(null, new object[] { new byte[] { 1, 2 }, new byte[] { 1, 2 } })!);
        Assert.False((bool)method.Invoke(null, new object[] { new byte[] { 1, 2 }, new byte[] { 1, 3 } })!);
        Assert.False((bool)method.Invoke(null, new object[] { new byte[] { 1, 2 }, new byte[] { 1 } })!);
    }
}
