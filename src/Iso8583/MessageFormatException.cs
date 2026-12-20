namespace Iso8583;

/// <summary>
/// The bytes are not a message this codec can read. <see cref="Position"/> is the offset, from the start of the
/// message, of the first byte that could not be read: a peer's message is debugged from a hex dump.
/// </summary>
public sealed class MessageFormatException : FormatException
{
    public MessageFormatException()
    {
    }

    public MessageFormatException(string message)
        : base(message)
    {
    }

    public MessageFormatException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public MessageFormatException(string message, int position)
        : base($"{message} (at byte {position})")
    {
        Position = position;
    }

    public int Position { get; }
}
