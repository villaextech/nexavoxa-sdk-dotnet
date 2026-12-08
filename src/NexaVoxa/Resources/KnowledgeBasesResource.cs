using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using NexaVoxa.Core;
using NexaVoxa.Models;

namespace NexaVoxa.Resources;

/// <summary>Knowledge bases: what agents answer from.</summary>
public sealed class KnowledgeBasesResource
{
    private readonly NexaVoxaClient _client;

    internal KnowledgeBasesResource(NexaVoxaClient client)
    {
        _client = client;
        Documents = new KnowledgeBaseDocumentsResource(client);
    }

    /// <summary>The documents in a knowledge base.</summary>
    public KnowledgeBaseDocumentsResource Documents { get; }

    /// <summary>Creates a knowledge base, optionally with text and web pages to start with.</summary>
    /// <param name="body">Its name and first content.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The new knowledge base.</returns>
    public Task<KnowledgeBase> CreateAsync(
        KnowledgeBaseCreateParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("knowledge_bases.create") { Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body))) },
            NexaVoxaJsonContext.Default.KnowledgeBase,
            options,
            cancellationToken);

    /// <summary>One page of your knowledge bases. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="query">The page size and cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<KnowledgeBase>> ListAsync(
        KnowledgeBaseListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(new ApiRequest("knowledge_bases.list"), query, NexaVoxaJsonContext.Default.KnowledgeBase, options, cancellationToken);

    /// <summary>Every knowledge base, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The knowledge bases.</returns>
    public IAsyncEnumerable<KnowledgeBase> ListAutoPagingAsync(
        KnowledgeBaseListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(new ApiRequest("knowledge_bases.list"), query, NexaVoxaJsonContext.Default.KnowledgeBase, options, cancellationToken);

    /// <summary>A knowledge base, with its document counts by status.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The knowledge base.</returns>
    public Task<KnowledgeBase> GetAsync(
        string kbId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("knowledge_bases.get") { PathParams = new (string, object?)[] { ("kb_id", kbId) } },
            NexaVoxaJsonContext.Default.KnowledgeBase,
            options,
            cancellationToken);

    /// <summary>Deletes a knowledge base and its documents.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        string kbId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("knowledge_bases.delete") { PathParams = new (string, object?)[] { ("kb_id", kbId) } },
            options,
            cancellationToken);
}

/// <summary>The documents in a knowledge base: text, web pages and files, indexed in the background.</summary>
public sealed class KnowledgeBaseDocumentsResource
{
    private readonly NexaVoxaClient _client;

    internal KnowledgeBaseDocumentsResource(NexaVoxaClient client)
    {
        _client = client;
    }

    /// <summary>One page of a knowledge base's documents. <c>await foreach</c> over it for all of them.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="query">The page size and cursor.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The first page.</returns>
    public Task<Page<KnowledgeBaseDocument>> ListAsync(
        string kbId,
        DocumentListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.PageAsync(Request("knowledge_bases.documents.list", kbId), query, NexaVoxaJsonContext.Default.KnowledgeBaseDocument, options, cancellationToken);

    /// <summary>Every document of a knowledge base, fetched a page at a time as the loop reaches it.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="query">The page size and the cursor to start after.</param>
    /// <param name="options">Settings for these requests.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The documents.</returns>
    public IAsyncEnumerable<KnowledgeBaseDocument> ListAutoPagingAsync(
        string kbId,
        DocumentListParams? query = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.AutoPage(Request("knowledge_bases.documents.list", kbId), query, NexaVoxaJsonContext.Default.KnowledgeBaseDocument, options, cancellationToken);

    /// <summary>Adds text or a web page, to index in the background.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="body">The text or URL, and a title.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The document, pending.</returns>
    public Task<KnowledgeBaseDocument> AddAsync(
        string kbId,
        DocumentAddParams body,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var request = Request("knowledge_bases.documents.add", kbId);
        request.Body = ApiRequest.Fields(body ?? throw new ArgumentNullException(nameof(body)));
        return _client.RequestAsync(request, NexaVoxaJsonContext.Default.KnowledgeBaseDocument, options, cancellationToken);
    }

    /// <summary>Uploads a PDF, .txt or .md file (up to 10 MB) to index in the background.</summary>
    /// <remarks>
    /// The body is built once: every retry sends the same bytes. With your own
    /// <see cref="RequestOptions.IdempotencyKey"/>, the multipart boundary is derived from it, so
    /// the same upload sent again from anywhere is the same bytes too.
    /// </remarks>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="file">The file (see <see cref="FileUpload.FromPath"/>).</param>
    /// <param name="fields">A title and your own id for it.</param>
    /// <param name="options">Settings for this request. <c>ExtraBody</c> is not allowed (the body is a file).</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The document, pending.</returns>
    public Task<KnowledgeBaseDocument> UploadAsync(
        string kbId,
        FileUpload file,
        DocumentUploadParams? fields = null,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        Guard.NotNull(file, nameof(file));

        var formFields = new List<KeyValuePair<string, string>>();
        if (fields?.Title is not null)
        {
            formFields.Add(new KeyValuePair<string, string>("title", fields.Title));
        }

        if (fields?.DocId is not null)
        {
            formFields.Add(new KeyValuePair<string, string>("doc_id", fields.DocId));
        }

        var seed = options?.IdempotencyKey is null ? null : HttpText.CheckIdempotencyKey(options.IdempotencyKey);
        var (content, contentType) = Multipart.Encode(formFields, "file", file, seed);
        var request = Request("knowledge_bases.documents.upload", kbId);
        request.Content = content;
        request.ContentType = contentType;
        return _client.RequestAsync(request, NexaVoxaJsonContext.Default.KnowledgeBaseDocument, options, cancellationToken);
    }

    /// <summary>A document, with its status (<see cref="DocumentStatus"/>).</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="docId">The document's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The document.</returns>
    public Task<KnowledgeBaseDocument> GetAsync(
        string kbId,
        string docId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestAsync(
            new ApiRequest("knowledge_bases.documents.get")
            {
                PathParams = new (string, object?)[] { ("kb_id", kbId), ("doc_id", docId) },
            },
            NexaVoxaJsonContext.Default.KnowledgeBaseDocument,
            options,
            cancellationToken);

    /// <summary>Deletes a document: agents no longer answer from it.</summary>
    /// <param name="kbId">The knowledge base's id.</param>
    /// <param name="docId">The document's id.</param>
    /// <param name="options">Settings for this request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response (no content).</returns>
    public Task<ApiResponse> DeleteAsync(
        string kbId,
        string docId,
        RequestOptions? options = null,
        CancellationToken cancellationToken = default) =>
        _client.RequestEmptyAsync(
            new ApiRequest("knowledge_bases.documents.delete")
            {
                PathParams = new (string, object?)[] { ("kb_id", kbId), ("doc_id", docId) },
            },
            options,
            cancellationToken);

    private static ApiRequest Request(string operation, string kbId) =>
        new(operation) { PathParams = new (string, object?)[] { ("kb_id", kbId) } };
}
