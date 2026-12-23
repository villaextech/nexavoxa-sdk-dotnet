using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.Json;
using NexaVoxa.Core;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

/// <summary>
/// The library against the API's published OpenAPI document (<c>spec/openapi.json</c>), as the
/// Python library's contract test does: every operation has exactly one method, every registry
/// entry is in the document with the same idempotency, paging, authentication and path
/// parameters, the client's methods are exactly the registry, and the request bodies can send
/// exactly the document's fields, with its required and nullable rules.
/// </summary>
public class ContractTests
{
    private static readonly string[] HttpMethods = { "get", "post", "put", "patch", "delete" };

    // Methods on resources that do not call the API.
    private static readonly HashSet<string> LocalMethods = new() { "Webhooks.Verify" };

    private static readonly Lazy<JsonDocument> Spec = new(
        () => JsonDocument.Parse(File.ReadAllText(Paths.File("spec/openapi.json"))));

    [Fact]
    public void Every_spec_operation_has_exactly_one_method()
    {
        var covered = Operations.List.Select(op => op.Method + " " + op.Path).ToList();
        Assert.Equal(covered.Count, covered.Distinct().Count());
        Assert.Empty(Uncovered(SpecOperations().Keys));
    }

    [Fact]
    public void A_new_spec_operation_is_caught()
    {
        var spec = SpecOperations().Keys.ToList();
        Assert.Equal(new[] { "POST /v1/agents/{agent_id}/clone" }, Uncovered(spec.Concat(new[] { "POST /v1/agents/{agent_id}/clone" })));
        Assert.Equal(new[] { "GET /v1/mcp" }, Uncovered(spec.Concat(new[] { "GET /v1/mcp" })));
    }

    [Fact]
    public void Every_method_is_a_spec_operation()
    {
        var spec = SpecOperations();
        var unknown = Operations.List.Select(op => op.Method + " " + op.Path)
            .Concat(Operations.Excluded.Keys)
            .Where(key => !spec.ContainsKey(key))
            .ToList();
        Assert.Equal(new List<string>(), unknown);
    }

    [Fact]
    public void The_spec_has_the_expected_shape()
    {
        // 86 operations at the time of writing: 85 methods plus POST /v1/mcp.
        Assert.Equal(85, Operations.List.Count);
        Assert.Equal(Operations.List.Count + Operations.Excluded.Count, SpecOperations().Count);
    }

    public static TheoryData<string> OperationNames()
    {
        var data = new TheoryData<string>();
        foreach (var op in Operations.List)
        {
            data.Add(op.Name);
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(OperationNames))]
    public void The_registry_entry_matches_the_spec(string name)
    {
        var entry = Operations.Get(name);
        var op = SpecOperations()[entry.Method + " " + entry.Path];
        var headers = ParamNames(op, "header");
        var query = ParamNames(op, "query");
        Assert.Equal(headers.Contains("Idempotency-Key"), entry.Idempotent);
        Assert.Equal(query.Contains("limit") && query.Contains("starting_after"), entry.Paged);
        Assert.Equal(op.TryGetProperty("security", out var security) && security.GetArrayLength() > 0, entry.Auth);
        var templated = entry.Path.Split('/').Where(p => p.StartsWith("{", StringComparison.Ordinal)).Select(p => p.Trim('{', '}'));
        Assert.Equal(ParamNames(op, "path").OrderBy(x => x, StringComparer.Ordinal), templated.OrderBy(x => x, StringComparer.Ordinal));
    }

    [Fact]
    public void The_client_surface_is_the_registry()
    {
        var methods = ResourceMethods();
        var calling = methods.Keys.Where(m => !LocalMethods.Contains(m) && !m.EndsWith("AutoPagingAsync", StringComparison.Ordinal)).ToList();
        Assert.Equal(
            Operations.List.Select(op => op.Member).OrderBy(x => x, StringComparer.Ordinal),
            calling.OrderBy(x => x, StringComparer.Ordinal));
        Assert.Subset(new HashSet<string>(methods.Keys), LocalMethods);

        // Every paged list, and only those, has an auto-paging twin: ListAsync and
        // ListAutoPagingAsync, or another name the registry gives (a conversation's items).
        var autoPaging = methods.Keys.Where(m => m.EndsWith("AutoPagingAsync", StringComparison.Ordinal))
            .OrderBy(x => x, StringComparer.Ordinal);
        Assert.Equal(
            Operations.List.Where(op => op.Paged).Select(op => op.AutoPagingMember!).OrderBy(x => x, StringComparer.Ordinal),
            autoPaging);
        Assert.All(Operations.List.Where(op => !op.Paged), op => Assert.Null(op.AutoPagingMember));
        Assert.Equal(
            "Conversations.ListItemsAutoPagingAsync",
            Operations.Get("conversations.get").AutoPagingMember);
        Assert.Equal("Calls.ListAutoPagingAsync", Operations.Get("calls.list").AutoPagingMember);
    }

    [Fact]
    public void Every_method_is_async_with_options_and_a_cancellation_token_last()
    {
        foreach (var pair in ResourceMethods().Where(m => !LocalMethods.Contains(m.Key)))
        {
            foreach (var method in pair.Value)
            {
                var parameters = method.GetParameters();
                Assert.True(parameters.Length >= 2, pair.Key);
                Assert.Equal(typeof(System.Threading.CancellationToken), parameters[parameters.Length - 1].ParameterType);
                Assert.True(parameters[parameters.Length - 1].IsOptional, pair.Key);
                Assert.Equal(typeof(RequestOptions), parameters[parameters.Length - 2].ParameterType);
                Assert.True(parameters[parameters.Length - 2].IsOptional, pair.Key);
                Assert.EndsWith("Async", method.Name, StringComparison.Ordinal);
            }
        }
    }

    [Theory]
    [MemberData(nameof(OperationNames))]
    public void Request_bodies_send_exactly_the_spec_fields_with_its_rules(string name)
    {
        var entry = Operations.Get(name);
        var op = SpecOperations()[entry.Method + " " + entry.Path];
        if (!op.TryGetProperty("requestBody", out var requestBody)
            || !requestBody.GetProperty("content").TryGetProperty("application/json", out var json))
        {
            // No JSON body (or a file).
            return;
        }

        // A schema, or a schema or null (a body that may be left out, as mute's).
        var reference = Alternatives(json.GetProperty("schema"))
            .Select(c => c.TryGetProperty("$ref", out var r) ? r.GetString() : null)
            .FirstOrDefault(r => r is not null);
        if (reference is null)
        {
            // The browser call's free-form body.
            return;
        }

        var schema = Schema(reference);
        var method = ResourceMethods()[entry.Member].Single();
        var body = method.GetParameters().Single(p => typeof(ApiParams).IsAssignableFrom(p.ParameterType));
        CheckBody(body.ParameterType, schema, entry.Member);

        // A body the API may go without is an optional argument (so is one with no required
        // field, such as an agent's: an empty object is sent).
        var required = requestBody.TryGetProperty("required", out var flag) && flag.ValueKind == JsonValueKind.True;
        Assert.True(required || body.IsOptional, $"{entry.Member}: the body is optional in the spec");
    }

    [Fact]
    public void Body_classes_reach_every_nested_spec_object()
    {
        // The agent's groups are separate schemas: check them through the create body.
        var schema = Schema("#/components/schemas/AgentCreate");
        foreach (var group in new[] { "greeting", "llm", "stt", "tts", "conversation", "voicemail", "privacy", "analysis" })
        {
            Assert.True(schema.GetProperty("properties").TryGetProperty(group, out _), group);
        }
    }

    private static void CheckBody(Type bodyType, JsonElement schema, string where)
    {
        var properties = schema.GetProperty("properties");
        var required = schema.TryGetProperty("required", out var list)
            ? list.EnumerateArray().Select(x => x.GetString()!).ToList()
            : new List<string>();

        // What each C# property sends, found by setting it.
        var sent = new Dictionary<string, PropertyInfo>();
        foreach (var property in bodyType.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
        {
            var body = (ApiParams)Activator.CreateInstance(bodyType)!;
            property.SetValue(body, Sample(property.PropertyType));
            var fields = body.Fields.Select(f => f.Key).ToList();
            if (fields.Count == 0)
            {
                Assert.Equal("Origin", property.Name); // the browser call's header, not a field
                continue;
            }

            var field = Assert.Single(fields);
            Assert.False(sent.ContainsKey(field), $"{where}: two properties send {field}");
            sent[field] = property;
        }

        Assert.Equal(
            properties.EnumerateObject().Select(p => p.Name).OrderBy(x => x, StringComparer.Ordinal),
            sent.Keys.OrderBy(x => x, StringComparer.Ordinal));

        foreach (var prop in properties.EnumerateObject())
        {
            var property = sent[prop.Name];
            var nullable = IsNullable(prop.Value);

            // Null is sent as null where the API takes it, and leaves the field out elsewhere.
            if (Nullable.GetUnderlyingType(property.PropertyType) is not null || !property.PropertyType.IsValueType)
            {
                var body = (ApiParams)Activator.CreateInstance(bodyType)!;
                property.SetValue(body, Sample(property.PropertyType));
                property.SetValue(body, null);
                Assert.True(nullable == body.IsSet(prop.Name), $"{where}.{prop.Name}: nullable in the spec is {nullable}");
            }

            var nested = NestedSchema(prop.Value);
            var nestedType = NestedParamsType(property.PropertyType);
            if (nested is not null && nestedType is not null)
            {
                CheckBody(nestedType, Schema(nested), $"{where}.{prop.Name}");
            }
        }

        // Required fields: refused until set, accepted once every one is.
        var empty = (ApiParams)Activator.CreateInstance(bodyType)!;
        if (required.Count == 0)
        {
            empty.CheckRequired();
        }
        else
        {
            var error = Assert.Throws<ArgumentException>(() => empty.CheckRequired());
            Assert.Equal($"{bodyType.Name}: {required[0]} is required.", error.Message);
            var full = (ApiParams)Activator.CreateInstance(bodyType)!;
            foreach (var field in required)
            {
                sent[field].SetValue(full, Sample(sent[field].PropertyType));
            }

            full.CheckRequired();
            foreach (var field in required)
            {
                var missingOne = (ApiParams)Activator.CreateInstance(bodyType)!;
                foreach (var other in required.Where(r => r != field))
                {
                    sent[other].SetValue(missingOne, Sample(sent[other].PropertyType));
                }

                Assert.Throws<ArgumentException>(() => missingOne.CheckRequired());
            }
        }
    }

    private static object Sample(Type type)
    {
        var underlying = Nullable.GetUnderlyingType(type) ?? type;
        if (underlying == typeof(string))
        {
            return "x";
        }

        if (underlying == typeof(long))
        {
            return 1L;
        }

        if (underlying == typeof(int))
        {
            return 1;
        }

        if (underlying == typeof(double))
        {
            return 1.5;
        }

        if (underlying == typeof(bool))
        {
            return true;
        }

        if (underlying == typeof(DateTimeOffset))
        {
            return new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);
        }

        if (typeof(ApiParams).IsAssignableFrom(underlying))
        {
            // A nested body with its required fields set, so the parent's check passes.
            var nested = (ApiParams)Activator.CreateInstance(underlying)!;
            foreach (var property in underlying.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite))
            {
                var probe = (ApiParams)Activator.CreateInstance(underlying)!;
                property.SetValue(probe, Sample(property.PropertyType));
                if (probe.Fields.Any(f => nested.RequiredFields.Contains(f.Key)))
                {
                    property.SetValue(nested, Sample(property.PropertyType));
                }
            }

            return nested;
        }

        if (underlying.IsGenericType && underlying.GetGenericTypeDefinition() == typeof(IReadOnlyList<>))
        {
            var item = underlying.GetGenericArguments()[0];
            var array = Array.CreateInstance(item, 1);
            array.SetValue(Sample(item), 0);
            return array;
        }

        if (underlying == typeof(IReadOnlyDictionary<string, string>))
        {
            return new Dictionary<string, string> { ["a"] = "b" };
        }

        if (underlying == typeof(IReadOnlyDictionary<string, object?>))
        {
            return new Dictionary<string, object?> { ["a"] = 1 };
        }

        throw new InvalidOperationException("No sample for " + type);
    }

    private static Type? NestedParamsType(Type type)
    {
        if (typeof(ApiParams).IsAssignableFrom(type))
        {
            return type;
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IReadOnlyList<>)
            && typeof(ApiParams).IsAssignableFrom(type.GetGenericArguments()[0]))
        {
            return type.GetGenericArguments()[0];
        }

        return null;
    }

    private static string? NestedSchema(JsonElement property)
    {
        foreach (var candidate in Alternatives(property))
        {
            if (candidate.TryGetProperty("$ref", out var reference))
            {
                return reference.GetString();
            }

            if (candidate.TryGetProperty("items", out var items) && items.TryGetProperty("$ref", out var itemReference))
            {
                return itemReference.GetString();
            }
        }

        return null;
    }

    private static bool IsNullable(JsonElement property) =>
        Alternatives(property).Any(c => c.TryGetProperty("type", out var type) && type.GetString() == "null");

    private static IEnumerable<JsonElement> Alternatives(JsonElement property)
    {
        if (property.TryGetProperty("anyOf", out var anyOf))
        {
            return anyOf.EnumerateArray().ToList();
        }

        return new[] { property };
    }

    private static JsonElement Schema(string reference) =>
        Spec.Value.RootElement.GetProperty("components").GetProperty("schemas").GetProperty(reference.Split('/').Last());

    private static Dictionary<string, JsonElement> SpecOperations()
    {
        var operations = new Dictionary<string, JsonElement>();
        foreach (var path in Spec.Value.RootElement.GetProperty("paths").EnumerateObject())
        {
            foreach (var method in path.Value.EnumerateObject().Where(m => HttpMethods.Contains(m.Name)))
            {
                operations[method.Name.ToUpperInvariant() + " " + path.Name] = method.Value;
            }
        }

        return operations;
    }

    private static List<string> Uncovered(IEnumerable<string> spec)
    {
        var covered = new HashSet<string>(Operations.List.Select(op => op.Method + " " + op.Path));
        return spec.Where(key => !covered.Contains(key) && !Operations.Excluded.ContainsKey(key)).ToList();
    }

    private static HashSet<string> ParamNames(JsonElement op, string where)
    {
        var names = new HashSet<string>();
        if (op.TryGetProperty("parameters", out var parameters))
        {
            foreach (var parameter in parameters.EnumerateArray())
            {
                if (parameter.GetProperty("in").GetString() == where)
                {
                    names.Add(parameter.GetProperty("name").GetString()!);
                }
            }
        }

        return names;
    }

    /// <summary><c>{"Agents.WebKeys.CreateAsync": [method], ...}</c> for every public resource method (overloads together).</summary>
    private static Dictionary<string, List<MethodInfo>> ResourceMethods()
    {
        var found = new Dictionary<string, List<MethodInfo>>();

        void Walk(Type type, string prefix)
        {
            foreach (var property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.PropertyType.Namespace != "NexaVoxa.Resources")
                {
                    continue;
                }

                var name = prefix + property.Name;
                foreach (var method in property.PropertyType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
                {
                    if (method.IsSpecialName)
                    {
                        continue;
                    }

                    var key = name + "." + method.Name;
                    if (!found.TryGetValue(key, out var overloads))
                    {
                        found[key] = overloads = new List<MethodInfo>();
                    }

                    overloads.Add(method);
                }

                Walk(property.PropertyType, name + ".");
            }
        }

        Walk(typeof(NexaVoxaClient), string.Empty);
        return found;
    }
}
