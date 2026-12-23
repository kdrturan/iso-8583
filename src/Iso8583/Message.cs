using System.Buffers;
using System.Collections.ObjectModel;
using System.Text;

namespace Iso8583;

/// <summary>
/// A whole message: its type and the values of its fields, by field number. The bitmap is not kept; it follows from
/// the fields. Bytes come in and go out through a <see cref="Specification"/>, which says how each field is written.
/// </summary>
/// <remarks>
/// <see cref="ToString"/> never shows a full card number: it is what ends up in logs.
/// </remarks>
public sealed class Message
{
    /// <summary>The longest message that can be sent: a two-byte length prefix says at most 65535.</summary>
    public const int MaxLength = ushort.MaxValue;

    private readonly Dictionary<int, string> _fields;

    /// <exception cref="ArgumentOutOfRangeException">A field number is not a data field: 2 to 128, except 65.</exception>
    public Message(MessageTypeIndicator type, IReadOnlyDictionary<int, string> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);

        foreach (var (number, value) in fields)
        {
            if (!Bitmap.IsDataField(number))
            {
                throw new ArgumentOutOfRangeException(nameof(fields), number, "A data field is between 2 and 128, and is not 65.");
            }

            ArgumentNullException.ThrowIfNull(value, nameof(fields));
        }

        Type = type;
        _fields = new Dictionary<int, string>(fields);
        Fields = _fields.AsReadOnly();
    }

    public MessageTypeIndicator Type { get; }

    public ReadOnlyDictionary<int, string> Fields { get; }

    /// <summary>The bitmap that says which fields the message carries.</summary>
    public Bitmap Bitmap => Bitmap.Of([.. _fields.Keys]);

    /// <exception cref="KeyNotFoundException">The message does not carry the field.</exception>
    public string this[int field] =>
        _fields.TryGetValue(field, out var value)
            ? value
            : throw new KeyNotFoundException($"The message does not carry field {field}.");

    /// <summary>
    /// Reads a whole message: the type, the bitmap, then each field the bitmap names, all as the specification says.
    /// Every byte must be used.
    /// </summary>
    /// <exception cref="MessageFormatException">
    /// The bytes are not such a message. Nothing else is thrown for any bytes: they come from a peer.
    /// </exception>
    public static Message Read(ReadOnlySpan<byte> message, Specification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);

        var type = MessageTypeIndicator.Read(message);
        var offset = MessageTypeIndicator.Length;
        var encoding = specification.BitmapEncoding;
        var bitmap = Bitmap.Read(message, offset, encoding);

        var fields = new Dictionary<int, string>();
        foreach (var field in bitmap.Fields)
        {
            if (!specification.Defines(field))
            {
                // The byte that carries the field's bit: a hex digit or a binary byte.
                throw new MessageFormatException(
                    $"Field {field} is in the bitmap, and not in the specification.",
                    offset + Bitmap.PositionOf(field, encoding));
            }
        }

        offset += bitmap.LengthIn(encoding);
        foreach (var field in bitmap.Fields)
        {
            fields[field] = specification[field].Read(message, ref offset);
        }

        if (offset != message.Length)
        {
            throw new MessageFormatException($"{message.Length - offset} bytes follow the last field.", offset);
        }

        return new Message(type, fields);
    }

    /// <summary>Writes the message as the specification says.</summary>
    /// <returns>The number of bytes written.</returns>
    /// <exception cref="ArgumentException">
    /// The specification does not define a field, a value does not fit its field, or the destination is too short.
    /// </exception>
    public int WriteTo(Span<byte> destination, Specification specification)
    {
        ArgumentNullException.ThrowIfNull(specification);

        var bitmap = Bitmap;
        foreach (var field in bitmap.Fields)
        {
            if (!specification.Defines(field))
            {
                throw new ArgumentException($"Field {field} is not in the specification.", nameof(specification));
            }
        }

        var offset = Type.WriteTo(destination);
        offset += bitmap.WriteTo(destination[offset..], specification.BitmapEncoding);
        foreach (var field in bitmap.Fields)
        {
            offset += specification[field].Write(_fields[field], destination[offset..]);
        }

        return offset;
    }

    /// <summary>The message as bytes, at most <see cref="MaxLength"/> of them.</summary>
    /// <exception cref="ArgumentException">As for <see cref="WriteTo"/>; also when the message is too long to send.</exception>
    public byte[] ToBytes(Specification specification)
    {
        var buffer = ArrayPool<byte>.Shared.Rent(MaxLength);
        try
        {
            var length = WriteTo(buffer.AsSpan(0, MaxLength), specification);

            return buffer[..length];
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }
    }

    /// <summary>The type and each field, for a log: <c>0100 2=411111******1111 3=000000 ...</c>.</summary>
    /// <remarks>
    /// PCI DSS allows at most the first six and the last four digits of a card number to be shown. The track data
    /// (35, 45) and the PIN block (52) are not shown at all.
    /// </remarks>
    public override string ToString()
    {
        var text = new StringBuilder(Type.ToString());
        foreach (var field in Bitmap.Fields)
        {
            text.Append(' ').Append(field).Append('=').Append(Shown(field, _fields[field]));
        }

        return text.ToString();
    }

    private static string Shown(int field, string value) => field switch
    {
        2 => MaskedPan(value),
        35 or 45 or 52 => "[hidden]",
        _ => value,
    };

    // A number too short to keep six digits hidden between the two ends is hidden whole.
    private static string MaskedPan(string pan) =>
        pan.Length < 16
            ? new string('*', pan.Length)
            : string.Concat(pan.AsSpan(0, 6), new string('*', pan.Length - 10), pan.AsSpan(pan.Length - 4));
}
