using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CodexEngine.Mcp;

/// <summary>
/// Implements adaptive dual-mode MCP Stdio stream wrapping.
/// Converts incoming standard MCP LSP-framed messages ("Content-Length: N\r\n\r\n{...}") 
/// AND line-delimited JSON messages ("{...}\n") into a unified stream for the MCP server,
/// and dynamically frames outgoing JSON-RPC messages according to the client's transport format.
/// </summary>
public static class McpStdioHeaderTransport
{
    public class FramingState
    {
        public bool IsHeaderFramed { get; set; } = false;
        public bool HasDetectedFraming { get; set; } = false;
    }

    private static readonly FramingState DefaultState = new();

    public class HeaderFramedInputStream : Stream
    {
        private readonly Stream _innerStream;
        private readonly MemoryStream _readBuffer = new();
        private readonly FramingState _state;

        public HeaderFramedInputStream(Stream innerStream, FramingState? state = null)
        {
            _innerStream = innerStream ?? throw new ArgumentNullException(nameof(innerStream));
            _state = state ?? DefaultState;
        }

        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush() { }
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override int Read(byte[] buffer, int offset, int count)
        {
            return ReadAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            if (_readBuffer.Position < _readBuffer.Length)
            {
                return _readBuffer.Read(buffer, offset, count);
            }

            _readBuffer.SetLength(0);
            _readBuffer.Position = 0;

            string? firstLine = await ReadLineInternalAsync(_innerStream, cancellationToken).ConfigureAwait(false);
            if (firstLine == null)
            {
                return 0; // EOF
            }

            string jsonMessage;
            if (firstLine.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                _state.IsHeaderFramed = true;
                _state.HasDetectedFraming = true;

                string lengthStr = firstLine.Substring("Content-Length:".Length).Trim();
                if (!int.TryParse(lengthStr, out int contentLength))
                {
                    contentLength = 0;
                }

                // Read headers until empty line
                while (true)
                {
                    string? headerLine = await ReadLineInternalAsync(_innerStream, cancellationToken).ConfigureAwait(false);
                    if (string.IsNullOrEmpty(headerLine))
                    {
                        break;
                    }
                }

                // Read payload of length contentLength
                byte[] payload = new byte[contentLength];
                int totalRead = 0;
                try
                {
                    while (totalRead < contentLength)
                    {
                        int bytesRead = await _innerStream.ReadAsync(payload.AsMemory(totalRead, contentLength - totalRead), cancellationToken).ConfigureAwait(false);
                        if (bytesRead == 0) break;
                        totalRead += bytesRead;
                    }
                }
                catch (IOException)
                {
                    return 0; // Graceful EOF on pipe disconnect
                }
                catch (ObjectDisposedException)
                {
                    return 0;
                }

                jsonMessage = Encoding.UTF8.GetString(payload, 0, totalRead);
            }
            else
            {
                if (!_state.HasDetectedFraming)
                {
                    _state.IsHeaderFramed = false;
                    _state.HasDetectedFraming = true;
                }
                jsonMessage = firstLine;
            }

            byte[] jsonBytes = Encoding.UTF8.GetBytes(jsonMessage.Trim() + "\n");
            _readBuffer.Write(jsonBytes, 0, jsonBytes.Length);
            _readBuffer.Position = 0;

            return _readBuffer.Read(buffer, offset, count);
        }

        private static async Task<string?> ReadLineInternalAsync(Stream stream, CancellationToken ct)
        {
            try
            {
                using var ms = new MemoryStream();
                byte[] buf = new byte[1];
                while (true)
                {
                    int r = await stream.ReadAsync(buf.AsMemory(0, 1), ct).ConfigureAwait(false);
                    if (r == 0)
                    {
                        if (ms.Length == 0) return null;
                        break;
                    }
                    byte b = buf[0];
                    if (b == (byte)'\n')
                    {
                        break;
                    }
                    if (b != (byte)'\r')
                    {
                        ms.WriteByte(b);
                    }
                }
                return Encoding.UTF8.GetString(ms.ToArray());
            }
            catch (IOException)
            {
                // Graceful EOF when client pipe disconnects ("No process is on the other end of the pipe")
                return null;
            }
            catch (ObjectDisposedException)
            {
                return null;
            }
        }
    }

    public class HeaderFramedOutputStream : Stream
    {
        private readonly Stream _innerStream;
        private readonly MemoryStream _lineBuffer = new();
        private readonly FramingState _state;

        public HeaderFramedOutputStream(Stream innerStream, FramingState? state = null)
        {
            _innerStream = innerStream ?? throw new ArgumentNullException(nameof(innerStream));
            _state = state ?? DefaultState;
        }

        public override bool CanRead => false;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override void Flush()
        {
            FlushInternalAsync(CancellationToken.None).GetAwaiter().GetResult();
        }

        public override async Task FlushAsync(CancellationToken cancellationToken)
        {
            await FlushInternalAsync(cancellationToken).ConfigureAwait(false);
        }

        private async Task FlushInternalAsync(CancellationToken cancellationToken)
        {
            if (_lineBuffer.Length > 0)
            {
                byte[] lineBytes = _lineBuffer.ToArray();
                _lineBuffer.SetLength(0);

                string lineStr = Encoding.UTF8.GetString(lineBytes).Trim();
                if (!string.IsNullOrEmpty(lineStr))
                {
                    byte[] payload = Encoding.UTF8.GetBytes(lineStr);

                    if (_state.IsHeaderFramed)
                    {
                        // LSP Content-Length Framing
                        string header = $"Content-Length: {payload.Length}\r\n\r\n";
                        byte[] headerBytes = Encoding.UTF8.GetBytes(header);

                        await _innerStream.WriteAsync(headerBytes.AsMemory(), cancellationToken).ConfigureAwait(false);
                        await _innerStream.WriteAsync(payload.AsMemory(), cancellationToken).ConfigureAwait(false);
                        await _innerStream.WriteAsync(Encoding.UTF8.GetBytes("\r\n").AsMemory(), cancellationToken).ConfigureAwait(false);
                    }
                    else
                    {
                        // Standard MCP Newline-Delimited JSON
                        await _innerStream.WriteAsync(payload.AsMemory(), cancellationToken).ConfigureAwait(false);
                        await _innerStream.WriteAsync(Encoding.UTF8.GetBytes("\n").AsMemory(), cancellationToken).ConfigureAwait(false);
                    }
                }
            }
            await _innerStream.FlushAsync(cancellationToken).ConfigureAwait(false);
        }

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count)
        {
            WriteAsync(buffer, offset, count, CancellationToken.None).GetAwaiter().GetResult();
        }

        public override async Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => throw new NotSupportedException();

        public override async Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            for (int i = 0; i < count; i++)
            {
                byte b = buffer[offset + i];
                if (b == (byte)'\n')
                {
                    await FlushInternalAsync(cancellationToken).ConfigureAwait(false);
                }
                else if (b != (byte)'\r')
                {
                    _lineBuffer.WriteByte(b);
                }
            }
        }
    }
}
