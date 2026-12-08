using System;
using System.Collections.Generic;

namespace NexaVoxa.Models;

/// <summary>
/// The base of every request body: it sends only the fields you set.
/// </summary>
/// <remarks>
/// A field you never set is left out of the request, so an update changes only what you set.
/// Setting a field to <see langword="null"/> sends JSON <c>null</c> where the API takes one: on
/// <see cref="AgentUpdateParams"/>, <c>WelcomeMessage = null</c> turns the greeting off, while
/// leaving <c>WelcomeMessage</c> unset keeps it. Where the API takes no <c>null</c>, setting
/// <see langword="null"/> leaves the field out again. A request object is not thread-safe: make
/// one per request.
/// </remarks>
public abstract class ApiParams
{
    private readonly List<KeyValuePair<string, object?>> _fields = new();
    private readonly string[] _required;

    /// <summary>Creates a body whose <paramref name="required"/> fields must be set before sending.</summary>
    /// <param name="required">The API names of the fields the API requires.</param>
    private protected ApiParams(params string[] required)
    {
        _required = required;
    }

    /// <summary>The fields set so far, in the order they were first set, by their API names.</summary>
    internal IReadOnlyList<KeyValuePair<string, object?>> Fields => _fields;

    /// <summary>The API names of the fields the API requires.</summary>
    internal IReadOnlyList<string> RequiredFields => _required;

    /// <summary>Whether the field with this API name is set (it is sent, perhaps as null).</summary>
    internal bool IsSet(string name) => IndexOf(name) >= 0;

    /// <summary>The value of a field, or the type's default when it is not set.</summary>
    private protected T Get<T>(string name)
    {
        var index = IndexOf(name);
        return index >= 0 && _fields[index].Value is T value ? value : default!;
    }

    /// <summary>Sets a field the API takes <c>null</c> for: null is sent as JSON null.</summary>
    private protected void SetNullable(string name, object? value) => Put(name, value);

    /// <summary>Sets a field the API takes no <c>null</c> for: null leaves the field out.</summary>
    private protected void SetOptional(string name, object? value)
    {
        if (value is null)
        {
            var index = IndexOf(name);
            if (index >= 0)
            {
                _fields.RemoveAt(index);
            }
        }
        else
        {
            Put(name, value);
        }
    }

    /// <summary>Refuses a body that lacks a field the API requires, before anything is sent.</summary>
    internal void CheckRequired()
    {
        foreach (var name in _required)
        {
            if (!IsSet(name))
            {
                throw new ArgumentException($"{GetType().Name}: {name} is required.");
            }
        }

        foreach (var field in _fields)
        {
            switch (field.Value)
            {
                case ApiParams nested:
                    nested.CheckRequired();
                    break;
                case IEnumerable<ApiParams> items:
                    foreach (var item in items)
                    {
                        if (item is null)
                        {
                            throw new ArgumentException($"{GetType().Name}: {field.Key} has a null item.");
                        }

                        item.CheckRequired();
                    }

                    break;
                default:
                    break;
            }
        }
    }

    private void Put(string name, object? value)
    {
        var index = IndexOf(name);
        if (index >= 0)
        {
            _fields[index] = new KeyValuePair<string, object?>(name, value);
        }
        else
        {
            _fields.Add(new KeyValuePair<string, object?>(name, value));
        }
    }

    private int IndexOf(string name)
    {
        for (var i = 0; i < _fields.Count; i++)
        {
            if (string.Equals(_fields[i].Key, name, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return -1;
    }
}
