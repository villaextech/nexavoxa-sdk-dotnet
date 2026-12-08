using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace NexaVoxa.Models;

/// <summary>
/// The base of every object the API returns.
/// </summary>
/// <remarks>
/// Fields this version does not know are kept in <see cref="AdditionalProperties"/>, so a field
/// the API adds later never breaks a caller. Every field but an object's id is nullable: when the
/// API leaves one out, or sends <c>null</c>, it is <see langword="null"/>. Values with a fixed
/// set of choices (a status, an outcome) are strings, so a value the API adds later never throws;
/// classes such as <see cref="CallStatus"/> name the current ones. Times are
/// <see cref="DateTimeOffset"/> values (the API sends them in UTC).
/// </remarks>
public abstract record NexaVoxaModel : IJsonOnDeserialized
{
    /// <summary>Fields the API sent that this version of the library does not know, by their API names.</summary>
    [JsonExtensionData]
    public IDictionary<string, JsonElement>? AdditionalProperties { get; set; }

    /// <summary>
    /// The HTTP response this object came in: status, headers and request id. Null for an
    /// object nested in another one, and for one you made yourself.
    /// </summary>
    [JsonIgnore]
    public ApiResponse? Response { get; internal set; }

    /// <summary>
    /// The value equality of records compares the API's fields; the response an object came in
    /// and its unknown fields are not part of it.
    /// </summary>
    /// <param name="other">The object to compare with.</param>
    /// <returns>Whether both are the same type with equal fields.</returns>
    public virtual bool Equals(NexaVoxaModel? other) =>
        other is not null && EqualityContract == other.EqualityContract;

    /// <inheritdoc />
    public override int GetHashCode() => EqualityContract.GetHashCode();

    /// <summary>Leaves the response and the unknown fields out of <see cref="object.ToString"/>.</summary>
    /// <param name="builder">The text being built.</param>
    /// <returns>Whether anything was written.</returns>
    protected virtual bool PrintMembers(StringBuilder builder) => false;

    /// <inheritdoc />
    void IJsonOnDeserialized.OnDeserialized() => CheckRequired();

    /// <summary>Refuses an object whose id the API sent as null.</summary>
    private protected virtual void CheckRequired()
    {
    }

    /// <summary>Throws the error a missing required field gives.</summary>
    /// <param name="name">The field's API name.</param>
    private protected static void Missing(string name) =>
        throw new JsonException($"The required field '{name}' is null.");
}

/// <summary>
/// A list the API returns whole (not paged). Iterate it (or <see cref="Data"/>) for its items.
/// </summary>
/// <typeparam name="T">The type of the items.</typeparam>
/// <remarks>
/// Not abstract, and not made outside the library: an abstract record's compiler-made clone
/// method differs between the .NET 8 and the .NET Standard 2.0 builds (covariant returns), which
/// would make the two builds' public APIs differ.
/// </remarks>
public record ListObject<T> : NexaVoxaModel
{
    private protected ListObject()
    {
    }

    /// <summary>The object type: <c>list</c>.</summary>
    [JsonPropertyName("object")]
    public string? Object { get; init; }

    /// <summary>The items.</summary>
    [JsonPropertyName("data")]
    public IReadOnlyList<T> Data { get; init; } = Array.Empty<T>();

    /// <summary>How many items there are.</summary>
    [JsonIgnore]
    public int Count => Data.Count;

    /// <summary>The item at <paramref name="index"/>.</summary>
    /// <param name="index">The position, from 0.</param>
    public T this[int index] => Data[index];

    /// <summary>Iterates the items, so that <c>foreach (var item in list)</c> works.</summary>
    /// <returns>An enumerator over <see cref="Data"/>.</returns>
    public IEnumerator<T> GetEnumerator() => Data.GetEnumerator();

    private protected override void CheckRequired()
    {
        if (Data is null)
        {
            Missing("data");
        }
    }
}
