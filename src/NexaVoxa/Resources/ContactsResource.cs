using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Contacts: everyone who called, texted or wrote to you, and everyone you added.</summary>
public sealed class ContactsResource
{
    private readonly NexaVoxaClient _client;

    internal ContactsResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>
    /// One page of your contacts, newest first. <c>await foreach</c> over it for all of them.
    /// <see cref="Contact.Notes"/> is only on <see cref="GetAsync"/>.
    /// </summary>
    /// <param name="query">Filters, the page size and the cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<Contact>> ListAsync(
        ContactListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("contacts.list"), query, NexaVoxaJsonContext.Default.Contact, options, cancellationToken);

    /// <summary>Every contact that matches, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">Filters, the page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The contacts.</returns>
    public IAsyncEnumerable<Contact> ListAutoPagingAsync(
        ContactListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("contacts.list"), query, NexaVoxaJsonContext.Default.Contact, options, cancellationToken);

    /// <summary>
    /// Adds a contact, with a phone number, an email address or both. If you already have them,
    /// nothing is written: the answer is the existing contact as it is, with
    /// <see cref="Contact.Created"/> false.
    /// </summary>
    /// <remarks>
    /// A contact matches on the phone number first, then on the email address, so when the phone
    /// is new but the email is on another contact, that contact comes back and the new number is
    /// not stored. Use <see cref="UpdateAsync"/> to change the one you have.
    /// </remarks>
    /// <param name="body">The contact.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The contact, new or the one you had.</returns>
    public Task<Contact> CreateAsync(
        ContactCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("contacts.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.Contact,
            options,
            cancellationToken);

    /// <summary>
    /// A contact. <see cref="Contact.DisplayName"/> is always set: the name, else the number, else
    /// the email. What you said to each other is <see cref="ConversationsResource.GetAsync"/>, with
    /// this same id.
    /// </summary>
    /// <param name="contactId">The contact's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The contact.</returns>
    public Task<Contact> GetAsync(
        long contactId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("contacts.get") { PathParams = new (string, object?)[] { ("contact_id", contactId) } },
            NexaVoxaJsonContext.Default.Contact,
            options,
            cancellationToken);

    /// <summary>
    /// Changes a contact. Only the fields you set change. The phone number and the STOP can't be
    /// changed here.
    /// </summary>
    /// <param name="contactId">The contact's id.</param>
    /// <param name="body">The changes.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The contact as it is now.</returns>
    public Task<Contact> UpdateAsync(
        long contactId,
        ContactUpdateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("contacts.update")
            {
                PathParams = new (string, object?)[] { ("contact_id", contactId) },
                Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))),
            },
            NexaVoxaJsonContext.Default.Contact,
            options,
            cancellationToken);

    /// <summary>
    /// Deletes a contact, with their messages and notes, for good. Calls stay in your call history
    /// (<see cref="CallsResource.EraseAsync"/> erases one). In an organisation, the key's owner
    /// must be an organisation admin.
    /// </summary>
    /// <remarks>
    /// Someone who replied STOP keeps a contact with nothing but their number and the STOP, so
    /// that no later text can reach them.
    /// </remarks>
    /// <param name="contactId">The contact's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        long contactId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("contacts.delete") { PathParams = new (string, object?)[] { ("contact_id", contactId) } },
            options,
            cancellationToken);
}
