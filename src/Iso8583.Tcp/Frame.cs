using System.Buffers.Binary;

namespace Iso8583.Tcp;

/// <summary>
/// One message on a TCP connection: two bytes, big-endian, that give the length of the message, then the message.
/// </summary>
/// <remarks>
/// TCP carries a stream of bytes, not messages. One message may arrive in several pieces, and several messages in
/// one piece; without the length in front, the reader could not tell where a message ends. The length does not count
/// its own two bytes.
/// </remarks>
public static class Frame
{
    /// <summary>The length prefix: two bytes.</summary>
    public const int HeaderLength = 2;

    /// <summary>The longest message two bytes can announce.</summary>
    public const int MaxMessageLength = ushort.MaxValue;

    /// <summary>Writes the length and the message with one write, so that they leave together.</summary>
    /// <exception cref="ArgumentException">The message is longer than <see cref="MaxMessageLength"/>.</exception>
    public static async ValueTask WriteAsync(
        Stream stream, ReadOnlyMemory<byte> message, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);
        if (message.Length > MaxMessageLength)
        {
            throw new ArgumentException(
                $"A frame carries at most {MaxMessageLength} bytes, not {message.Length}.", nameof(message));
        }

        var frame = new byte[HeaderLength + message.Length];
        BinaryPrimitives.WriteUInt16BigEndian(frame, (ushort)message.Length);
        message.Span.CopyTo(frame.AsSpan(HeaderLength));

        await stream.WriteAsync(frame, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Reads the next message, waiting until all of its bytes have come, however many pieces they come in.
    /// </summary>
    /// <returns>The message, or <c>null</c> when the peer closed the connection between two messages.</returns>
    /// <exception cref="EndOfStreamException">The connection closed in the middle of a frame.</exception>
    public static async ValueTask<byte[]?> ReadAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(stream);

        // One read may return fewer bytes than asked for: a single byte, even. These calls read until they have all.
        var header = new byte[HeaderLength];
        var read = await stream.ReadAtLeastAsync(header, HeaderLength, throwOnEndOfStream: false, cancellationToken)
            .ConfigureAwait(false);
        if (read == 0)
        {
            return null;
        }

        if (read < HeaderLength)
        {
            throw new EndOfStreamException("The connection closed inside a length prefix.");
        }

        var message = new byte[BinaryPrimitives.ReadUInt16BigEndian(header)];
        try
        {
            await stream.ReadExactlyAsync(message, cancellationToken).ConfigureAwait(false);
        }
        catch (EndOfStreamException error)
        {
            throw new EndOfStreamException($"The connection closed inside a message of {message.Length} bytes.", error);
        }

        return message;
    }
}
