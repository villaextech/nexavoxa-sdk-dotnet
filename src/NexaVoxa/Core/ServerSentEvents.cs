using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NexaVoxa.Core;

/// <summary>One event of a <c>text/event-stream</c>.</summary>
internal sealed class ServerSentEvent
{
    public ServerSentEvent(string type, string data, string lastEventId)
    {
        Type = type;
        Data = data;
        LastEventId = lastEventId;
    }

    /// <summary>The <c>event:</c> field, or <c>message</c> when it had none.</summary>
    public string Type { get; }

    /// <summary>The <c>data:</c> lines, joined by line feeds.</summary>
    public string Data { get; }

    /// <summary>The stream's last event id when this event arrived (empty when none was sent yet).</summary>
    public string LastEventId { get; }
}

/// <summary>
/// Reads a <c>text/event-stream</c> as the HTML standard's EventSource does: lines end in CR, LF
/// or CRLF; a line starting with <c>:</c> is a comment; <c>event</c>, <c>data</c> and <c>id</c>
/// fields; one space after the colon is dropped; a blank line ends an event. The <c>retry</c>
/// field is ignored (the client keeps its own backoff).
/// </summary>
internal sealed class ServerSentEventReader
{
    /// <summary>The most an event (or one line) may hold, so a broken stream can't fill memory.</summary>
    public const int MaxEventBytes = 1024 * 1024;

    private readonly Stream _stream;
    private readonly TimeSpan _idleTimeout;
    private readonly Action _abort;
    private readonly byte[] _buffer = new byte[8192];
    private byte[] _line = new byte[256];
    private int _lineLength;
    private int _start;
    private int _end;
    private bool _endOfStream;
    private bool _skipLineFeed;
    private bool _firstLine = true;

    /// <param name="stream">The response body.</param>
    /// <param name="idleTimeout">How long one read may wait for data (a keep-alive counts).</param>
    /// <param name="abort">
    /// Closes the response, when a read times out or is cancelled. .NET Framework's response
    /// stream ignores the token once a read has started, so the read is ended by closing it.
    /// </param>
    /// <param name="lastEventId">The id to start from (the one sent as <c>Last-Event-ID</c>).</param>
    public ServerSentEventReader(Stream stream, TimeSpan idleTimeout, Action abort, string? lastEventId)
    {
        _stream = stream;
        _idleTimeout = idleTimeout;
        _abort = abort;
        LastEventId = lastEventId ?? string.Empty;
    }

    /// <summary>The stream's last event id: the last <c>id:</c> field read.</summary>
    public string LastEventId { get; private set; }

    /// <summary>Whether anything at all (a comment included) has been read.</summary>
    public bool ReceivedAny { get; private set; }

    /// <summary>The next event, or null when the stream ends (an event cut off by the end is dropped).</summary>
    /// <exception cref="TimeoutException">No data came within the idle timeout.</exception>
    /// <exception cref="InvalidDataException">An event is larger than <see cref="MaxEventBytes"/>.</exception>
    public async Task<ServerSentEvent?> ReadAsync(CancellationToken cancellationToken)
    {
        var data = new StringBuilder();
        var hasData = false;
        var type = string.Empty;
        while (true)
        {
            var line = await ReadLineAsync(cancellationToken).ConfigureAwait(false);
            if (line is null)
            {
                return null;
            }

            ReceivedAny = true;
            if (line.Length == 0)
            {
                if (!hasData)
                {
                    // Nothing to dispatch: only fields that set no data (or an id alone).
                    type = string.Empty;
                    continue;
                }

                if (data.Length > 0 && data[data.Length - 1] == '\n')
                {
                    data.Length--;
                }

                return new ServerSentEvent(type.Length == 0 ? "message" : type, data.ToString(), LastEventId);
            }

            if (line[0] == ':')
            {
                continue; // a comment: the keep-alive
            }

            var colon = line.IndexOf(':');
            string field;
            string value;
            if (colon < 0)
            {
                field = line;
                value = string.Empty;
            }
            else
            {
                field = line.Substring(0, colon);
                value = colon + 1 < line.Length && line[colon + 1] == ' '
                    ? line.Substring(colon + 2)
                    : line.Substring(colon + 1);
            }

            switch (field)
            {
                case "event":
                    type = value;
                    break;
                case "data":
                    if (data.Length + value.Length + 1 > MaxEventBytes)
                    {
                        throw TooLarge();
                    }

                    data.Append(value).Append('\n');
                    hasData = true;
                    break;
                case "id":
                    if (value.IndexOf('\0') < 0)
                    {
                        LastEventId = value;
                    }

                    break;
                default:
                    break; // retry, and any field this reader does not know
            }
        }
    }

    private static InvalidDataException TooLarge() =>
        new($"An event in the stream is larger than {MaxEventBytes.ToString(System.Globalization.CultureInfo.InvariantCulture)} bytes.");

    private async Task<string?> ReadLineAsync(CancellationToken cancellationToken)
    {
        while (true)
        {
            if (_start == _end)
            {
                if (_endOfStream)
                {
                    return null;
                }

                _start = 0;
                _end = await FillAsync(cancellationToken).ConfigureAwait(false);
                if (_end == 0)
                {
                    _endOfStream = true;
                    return null;
                }
            }

            if (_skipLineFeed)
            {
                // The LF of a CRLF that the last read cut after the CR.
                _skipLineFeed = false;
                if (_buffer[_start] == (byte)'\n')
                {
                    _start++;
                    continue;
                }
            }

            var end = _start;
            while (end < _end && _buffer[end] != (byte)'\n' && _buffer[end] != (byte)'\r')
            {
                end++;
            }

            var count = end - _start;
            if (_lineLength + count > MaxEventBytes)
            {
                throw TooLarge();
            }

            if (_lineLength + count > _line.Length)
            {
                Array.Resize(ref _line, Math.Min(Math.Max(_line.Length * 2, _lineLength + count), MaxEventBytes));
            }

            Buffer.BlockCopy(_buffer, _start, _line, _lineLength, count);
            _lineLength += count;
            if (end == _end)
            {
                _start = _end;
                continue;
            }

            _skipLineFeed = _buffer[end] == (byte)'\r';
            _start = end + 1;
            var text = Encoding.UTF8.GetString(_line, 0, _lineLength);
            _lineLength = 0;
            if (_firstLine)
            {
                _firstLine = false;
                if (text.Length > 0 && text[0] == '\uFEFF')
                {
                    text = text.Substring(1); // a byte order mark
                }
            }

            return text;
        }
    }

    private async Task<int> FillAsync(CancellationToken cancellationToken)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        if (_idleTimeout != Timeout.InfiniteTimeSpan)
        {
            idle.CancelAfter(_idleTimeout);
        }

        // Closing the response ends a read that ignores the token (.NET Framework's does).
        using var registration = idle.Token.Register(_abort);
        try
        {
#if NET5_0_OR_GREATER
            return await _stream.ReadAsync(_buffer.AsMemory(), idle.Token).ConfigureAwait(false);
#else
            return await _stream.ReadAsync(_buffer, 0, _buffer.Length, idle.Token).ConfigureAwait(false);
#endif
        }
        catch (Exception e) when (!cancellationToken.IsCancellationRequested && idle.IsCancellationRequested)
        {
            throw new TimeoutException(
                $"No data from the event stream in {_idleTimeout.TotalSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)} seconds.",
                e);
        }
    }
}
