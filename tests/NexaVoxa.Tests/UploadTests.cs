using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using NexaVoxa.Models;
using Xunit;

namespace NexaVoxa.Tests;

public class UploadTests
{
    private const string DocumentJson = "{\"id\":\"doc_1\",\"object\":\"knowledge_base_document\",\"status\":\"pending\"}";

    [Fact]
    public void The_body_layout_matches_the_python_library_byte_for_byte()
    {
        var file = FileUpload.FromBytes(Encoding.UTF8.GetBytes("hello"), "a \"b\"\r\n\\.txt");
        var fields = new List<KeyValuePair<string, string>> { new("title", "Prices"), new("doc_id", "p1") };
        var (body, contentType) = Multipart.Encode(fields, "file", file, null, boundary: "B");
        var expected =
            "--B\r\n"
            + "Content-Disposition: form-data; name=\"title\"\r\n"
            + "\r\n"
            + "Prices\r\n"
            + "--B\r\n"
            + "Content-Disposition: form-data; name=\"doc_id\"\r\n"
            + "\r\n"
            + "p1\r\n"
            + "--B\r\n"
            + "Content-Disposition: form-data; name=\"file\"; filename=\"a %22b%22%0D%0A\\\\.txt\"\r\n"
            + "Content-Type: text/plain\r\n"
            + "\r\n"
            + "hello\r\n"
            + "--B--\r\n";
        Assert.Equal(expected, Encoding.UTF8.GetString(body));
        Assert.Equal("multipart/form-data; boundary=B", contentType);
    }

    [Fact]
    public async Task Uploading_sends_one_body_with_its_length_and_the_same_bytes_on_retry()
    {
        using var t = new TestClient();
        t.Handler.Enqueue((_, _) => Task.FromResult(Responses.Error(503, "unavailable", "Down.")));
        t.Handler.Json(200, DocumentJson);
        var data = Encoding.UTF8.GetBytes("Parking is free behind the building.");
        var document = await t.Client.KnowledgeBases.Documents.UploadAsync(
            "kb_1",
            FileUpload.FromBytes(data, "parking.txt"),
            new DocumentUploadParams { Title = "Parking" });

        Assert.Equal("doc_1", document.Id);
        Assert.Equal(2, t.Requests.Count);
        var first = t.Requests[0];
        Assert.Equal("POST", first.Method);
        Assert.Equal("/v1/knowledge-bases/kb_1/documents/upload", first.PathAndQuery);
        Assert.Equal(first.Body, t.Requests[1].Body);
        Assert.Equal(first.Header("Content-Type"), t.Requests[1].Header("Content-Type"));
        Assert.Equal(first.Header("Idempotency-Key"), t.Requests[1].Header("Idempotency-Key"));
        Assert.Equal(first.Body!.Length.ToString(System.Globalization.CultureInfo.InvariantCulture), first.Header("Content-Length"));

        // A random boundary: 32 hex characters.
        var boundary = first.Header("Content-Type")!.Substring("multipart/form-data; boundary=".Length);
        Assert.Matches("^[0-9a-f]{32}$", boundary);
        var text = first.BodyText!;
        Assert.StartsWith("--" + boundary + "\r\nContent-Disposition: form-data; name=\"title\"\r\n\r\nParking\r\n", text, StringComparison.Ordinal);
        Assert.Contains("filename=\"parking.txt\"\r\nContent-Type: text/plain\r\n\r\nParking is free behind the building.\r\n", text, StringComparison.Ordinal);
        Assert.EndsWith("--" + boundary + "--\r\n", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Your_idempotency_key_fixes_the_boundary()
    {
        using var t = new TestClient();
        t.Handler.Json(200, DocumentJson).Json(200, DocumentJson);
        var options = new RequestOptions { IdempotencyKey = "upload-42" };
        await t.Client.KnowledgeBases.Documents.UploadAsync("kb_1", FileUpload.FromBytes(new byte[] { 1, 2, 3 }, "x.pdf"), null, options);
        await t.Client.KnowledgeBases.Documents.UploadAsync("kb_1", FileUpload.FromBytes(new byte[] { 1, 2, 3 }, "x.pdf"), null, options);

        var expected = "nexavoxa-" + Sha256Hex("nexavoxa-multipart:0:upload-42").Substring(0, 32);
        Assert.Equal("multipart/form-data; boundary=" + expected, t.Requests[0].Header("Content-Type"));
        Assert.Equal(t.Requests[0].Body, t.Requests[1].Body);
        Assert.Equal("upload-42", t.Requests[0].Header("Idempotency-Key"));
        Assert.Contains("Content-Type: application/pdf", t.Requests[0].BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_boundary_that_appears_in_the_file_is_skipped()
    {
        var first = "nexavoxa-" + Sha256Hex("nexavoxa-multipart:0:k").Substring(0, 32);
        var second = "nexavoxa-" + Sha256Hex("nexavoxa-multipart:1:k").Substring(0, 32);
        var file = FileUpload.FromBytes(Encoding.ASCII.GetBytes("before --" + first + " after"), "f.txt");
        var (_, contentType) = Multipart.Encode(new List<KeyValuePair<string, string>>(), "file", file, "k");
        Assert.Equal("multipart/form-data; boundary=" + second, contentType);

        var inField = Multipart.Encode(
            new List<KeyValuePair<string, string>> { new("title", "--" + first) },
            "file",
            FileUpload.FromBytes(new byte[] { 0 }, "f.txt"),
            "k");
        Assert.Equal("multipart/form-data; boundary=" + second, inField.ContentType);
    }

    [Fact]
    public async Task Files_from_a_path_a_stream_and_bytes()
    {
        var directory = Path.Combine(Path.GetTempPath(), "nexavoxa-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var path = Path.Combine(directory, "notes.MD");
            File.WriteAllText(path, "# Notes");
            var fromPath = FileUpload.FromPath(path);
            Assert.Equal("notes.MD", fromPath.FileName);
            Assert.Equal("text/markdown", fromPath.ContentType);
            Assert.Equal(7, fromPath.Length);

            using (var stream = File.OpenRead(path))
            {
                var fromFileStream = FileUpload.FromStream(stream);
                Assert.Equal("notes.MD", fromFileStream.FileName);
                Assert.True(stream.CanRead); // not closed
            }

            Assert.Throws<FileNotFoundException>(() => FileUpload.FromPath(Path.Combine(directory, "missing.pdf")));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }

        using var memory = new MemoryStream(Encoding.UTF8.GetBytes("abcdef"));
        memory.Position = 2;
        var fromStream = FileUpload.FromStream(memory, "part.bin", "application/x-custom");
        Assert.Equal(4, fromStream.Length);
        Assert.Equal("application/x-custom", fromStream.ContentType);

        var unnamed = Assert.Throws<ArgumentException>(() => FileUpload.FromStream(new MemoryStream(new byte[] { 1 })));
        Assert.StartsWith("Pass a fileName (e.g. \"notes.txt\")", unnamed.Message, StringComparison.Ordinal);
        Assert.Throws<ArgumentException>(() => FileUpload.FromBytes(new byte[] { 1 }, " "));

        Assert.Equal("application/octet-stream", FileUpload.FromBytes(new byte[] { 1 }, "data.docx").ContentType);
        Assert.Equal("application/octet-stream", FileUpload.FromBytes(new byte[] { 1 }, ".txt").ContentType);
        Assert.Equal("application/octet-stream", FileUpload.FromBytes(new byte[] { 1 }, "docs.pdf/notes").ContentType);
        Assert.Equal("application/octet-stream", FileUpload.FromBytes(new byte[] { 1 }, "noext").ContentType);
        Assert.Equal("text/plain", FileUpload.FromBytes(new byte[] { 1 }, "folder/..a.txt").ContentType);
        Assert.Equal("text/plain", FileUpload.FromBytes(new byte[] { 1 }, "a\\b.txt").ContentType);
        Assert.Equal("application/pdf", FileUpload.FromBytes(new byte[] { 1 }, "A.PDF").ContentType);
        Assert.Equal("text/markdown", FileUpload.FromBytes(new byte[] { 1 }, "a.markdown").ContentType);

        // The bytes are copied: changing the array afterwards changes nothing.
        var data = new byte[] { 1, 2 };
        var copied = FileUpload.FromBytes(data, "a.txt");
        data[0] = 9;
        Assert.Equal(1, copied.Data[0]);
        await Task.CompletedTask;
    }

    [Fact]
    public async Task A_non_seekable_stream_is_read_once()
    {
        using var t = new TestClient();
        t.Handler.Dropped();
        t.Handler.Json(200, DocumentJson);
        using var stream = new ForwardOnlyStream(Encoding.UTF8.GetBytes("one pass only"));
        await t.Client.KnowledgeBases.Documents.UploadAsync("kb_1", FileUpload.FromStream(stream, "once.txt"));
        Assert.Equal(2, t.Requests.Count);
        Assert.Equal(t.Requests[0].Body, t.Requests[1].Body);
        Assert.Contains("one pass only", t.Requests[1].BodyText, StringComparison.Ordinal);
    }

    [Fact]
    public void Extra_body_is_refused_on_an_upload()
    {
        using var t = new TestClient();
        var error = Assert.Throws<ArgumentException>(() =>
        {
            _ = t.Client.KnowledgeBases.Documents.UploadAsync(
                "kb_1",
                FileUpload.FromBytes(new byte[] { 1 }, "a.txt"),
                null,
                new RequestOptions { ExtraBody = new Dictionary<string, object?> { ["x"] = 1 } });
        });
        Assert.Equal(
            "ExtraBody can't be used with KnowledgeBases.Documents.UploadAsync: it sends a file, not JSON.",
            Messages.Plain(error));
        Assert.Empty(t.Requests);
    }

    private static string Sha256Hex(string text)
    {
        using var sha = SHA256.Create();
        return string.Concat(sha.ComputeHash(Encoding.UTF8.GetBytes(text)).Select(b => b.ToString("x2", System.Globalization.CultureInfo.InvariantCulture)));
    }

    private sealed class ForwardOnlyStream : Stream
    {
        private readonly MemoryStream _inner;

        public ForwardOnlyStream(byte[] data)
        {
            _inner = new MemoryStream(data);
        }

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => false;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => _inner.Read(buffer, offset, count);

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _inner.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
