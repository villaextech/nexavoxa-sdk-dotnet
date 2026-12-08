using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using NexaVoxa.Core;

namespace NexaVoxa;

/// <summary>
/// A file to upload to a knowledge base: a PDF, <c>.txt</c> or <c>.md</c> file of up to 10 MB.
/// </summary>
/// <remarks>
/// The file is read into memory once, when the <see cref="FileUpload"/> is made, so every retry
/// sends the same bytes (the API's Idempotency-Key check compares them) with a
/// <c>Content-Length</c> (the upload route requires one). The content type is guessed from the
/// file name unless you give one.
/// </remarks>
public sealed class FileUpload
{
    // Types the upload route accepts, by extension.
    private static readonly Dictionary<string, string> KnownTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".pdf"] = "application/pdf",
        [".txt"] = "text/plain",
        [".md"] = "text/markdown",
        [".markdown"] = "text/markdown",
    };

    private readonly byte[] _data;

    private FileUpload(byte[] data, string? fileName, string? contentType)
    {
        if (string.IsNullOrWhiteSpace(fileName))
        {
            throw new ArgumentException(
                "Pass a fileName (e.g. \"notes.txt\"): the API tells a PDF from text by the file's name and content.",
                nameof(fileName));
        }

        _data = data;
        FileName = fileName!;
        ContentType = string.IsNullOrWhiteSpace(contentType) ? GuessContentType(FileName) : contentType!;
    }

    /// <summary>The file name sent with it.</summary>
    public string FileName { get; }

    /// <summary>The content type sent with it.</summary>
    public string ContentType { get; }

    /// <summary>The file's size in bytes.</summary>
    public int Length => _data.Length;

    internal byte[] Data => _data;

    /// <summary>A file on disk, read now. Its name is sent with it.</summary>
    /// <param name="path">The file's path.</param>
    /// <param name="contentType">The content type; guessed from the name when null.</param>
    /// <returns>The upload.</returns>
    public static FileUpload FromPath(string path, string? contentType = null)
    {
        Guard.NotNull(path, nameof(path));

        return new FileUpload(File.ReadAllBytes(path), Path.GetFileName(path), contentType);
    }

    /// <summary>A file's bytes (copied now).</summary>
    /// <param name="data">The content.</param>
    /// <param name="fileName">The file name to send, e.g. <c>notes.txt</c>.</param>
    /// <param name="contentType">The content type; guessed from the name when null.</param>
    /// <returns>The upload.</returns>
    public static FileUpload FromBytes(byte[] data, string fileName, string? contentType = null)
    {
        Guard.NotNull(data, nameof(data));

        return new FileUpload((byte[])data.Clone(), fileName, contentType);
    }

    /// <summary>
    /// A stream's content, read now from its current position to its end. The stream is not
    /// closed. A <see cref="FileStream"/>'s file name is used when <paramref name="fileName"/> is
    /// null.
    /// </summary>
    /// <param name="stream">The content.</param>
    /// <param name="fileName">The file name to send; required unless <paramref name="stream"/> is a <see cref="FileStream"/>.</param>
    /// <param name="contentType">The content type; guessed from the name when null.</param>
    /// <returns>The upload.</returns>
    public static FileUpload FromStream(Stream stream, string? fileName = null, string? contentType = null)
    {
        Guard.NotNull(stream, nameof(stream));

        if (fileName is null && stream is FileStream file)
        {
            fileName = Path.GetFileName(file.Name);
        }

        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return new FileUpload(buffer.ToArray(), fileName, contentType);
    }

    internal static string GuessContentType(string fileName) =>
        KnownTypes.TryGetValue(Extension(fileName), out var type) ? type : "application/octet-stream";

    // The extension of a file name, by hand: Path.GetExtension refuses some characters on .NET
    // Framework, and a file name sent to the API may hold any. Only '/' separates folders here, as
    // in Python's posixpath.splitext, so a name reads the same on every OS; a name that is only
    // dots before its last dot (".txt", "..md") has no extension.
    private static string Extension(string fileName)
    {
        var name = fileName.Substring(fileName.LastIndexOf('/') + 1);
        var dot = name.LastIndexOf('.');
        if (dot < 0)
        {
            return string.Empty;
        }

        for (var i = 0; i < dot; i++)
        {
            if (name[i] != '.')
            {
                return name.Substring(dot);
            }
        }

        return string.Empty;
    }
}

/// <summary>Building a multipart/form-data body, once, as bytes.</summary>
internal static class Multipart
{
    private static readonly byte[] CrLf = { (byte)'\r', (byte)'\n' };

    /// <summary>
    /// The body and its <c>Content-Type</c>. With <paramref name="boundarySeed"/> (the caller's
    /// Idempotency-Key) the boundary is derived from it, so the same upload sent again from another
    /// process is the same bytes; without one it is random.
    /// </summary>
    public static (byte[] Body, string ContentType) Encode(
        IReadOnlyList<KeyValuePair<string, string>> fields,
        string fileField,
        FileUpload file,
        string? boundarySeed,
        string? boundary = null)
    {
        if (boundary is null)
        {
            var contents = new List<byte[]> { file.Data };
            foreach (var field in fields)
            {
                contents.Add(Encoding.UTF8.GetBytes(field.Value));
            }

            boundary = ChooseBoundary(boundarySeed, contents);
        }

        var marker = Encoding.ASCII.GetBytes("--" + boundary);
        using var body = new MemoryStream();
        var first = true;

        void Line(byte[] bytes)
        {
            if (!first)
            {
                body.Write(CrLf, 0, CrLf.Length);
            }

            first = false;
            body.Write(bytes, 0, bytes.Length);
        }

        foreach (var field in fields)
        {
            Line(marker);
            Line(Encoding.UTF8.GetBytes($"Content-Disposition: form-data; name=\"{Quote(field.Key)}\""));
            Line(Array.Empty<byte>());
            Line(Encoding.UTF8.GetBytes(field.Value));
        }

        Line(marker);
        Line(Encoding.UTF8.GetBytes(
            $"Content-Disposition: form-data; name=\"{Quote(fileField)}\"; filename=\"{Quote(file.FileName)}\""));
        Line(Encoding.UTF8.GetBytes("Content-Type: " + file.ContentType));
        Line(Array.Empty<byte>());
        Line(file.Data);
        Line(Encoding.ASCII.GetBytes("--" + boundary + "--"));
        Line(Array.Empty<byte>());
        return (body.ToArray(), "multipart/form-data; boundary=" + boundary);
    }

    /// <summary>The escaping browsers use for a name in Content-Disposition.</summary>
    internal static string Quote(string value) =>
        value.Replace("\\", "\\\\").Replace("\"", "%22").Replace("\r", "%0D").Replace("\n", "%0A");

    internal static string Boundary(string? seed, int attempt)
    {
        if (seed is null)
        {
            var random = new byte[16];
            using (var generator = RandomNumberGenerator.Create())
            {
                generator.GetBytes(random);
            }

            return Hex(random);
        }

        var material = Encoding.UTF8.GetBytes(
            "nexavoxa-multipart:" + attempt.ToString(CultureInfo.InvariantCulture) + ":" + seed);
#if NET5_0_OR_GREATER
        var digest = SHA256.HashData(material);
#else
        using var sha = SHA256.Create();
        var digest = sha.ComputeHash(material);
#endif
        return "nexavoxa-" + Hex(digest).Substring(0, 32);
    }

    /// <summary>A boundary that appears in none of <paramref name="contents"/>.</summary>
    private static string ChooseBoundary(string? seed, List<byte[]> contents)
    {
        for (var attempt = 0; ; attempt++)
        {
            var boundary = Boundary(seed, attempt);
            var marker = Encoding.ASCII.GetBytes("--" + boundary);
            if (!contents.Exists(content => Contains(content, marker)))
            {
                return boundary;
            }
        }
    }

    internal static bool Contains(byte[] haystack, byte[] needle)
    {
        var last = haystack.Length - needle.Length;
        for (var i = 0; i <= last; i++)
        {
            if (haystack[i] != needle[0])
            {
                continue;
            }

            var j = 1;
            while (j < needle.Length && haystack[i + j] == needle[j])
            {
                j++;
            }

            if (j == needle.Length)
            {
                return true;
            }
        }

        return false;
    }

    private static string Hex(byte[] bytes)
    {
        var builder = new StringBuilder(bytes.Length * 2);
        foreach (var b in bytes)
        {
            builder.Append(b.ToString("x2", CultureInfo.InvariantCulture));
        }

        return builder.ToString();
    }
}
