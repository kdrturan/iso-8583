using System.Globalization;
using System.Text;

namespace Iso8583;

/// <summary>
/// A field whose length changes from message to message, so the message carries it: first the length in ASCII
/// digits, then the value. LLVAR has two length digits (<c>n..19</c>: <c>16</c> then sixteen digits), LLLVAR three.
/// </summary>
/// <remarks>Nothing is filled: the length says where the value ends.</remarks>
public sealed record VariableField : FieldDefinition
{
    public VariableField(FieldContent content, int lengthDigits, int maxLength)
        : base(content)
    {
        if (lengthDigits is not (2 or 3))
        {
            throw new ArgumentOutOfRangeException(nameof(lengthDigits), lengthDigits, "LLVAR has 2 length digits, LLLVAR 3.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxLength);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxLength, lengthDigits == 2 ? 99 : 999);

        LengthDigits = lengthDigits;
        MaxLength = maxLength;
    }

    /// <summary>2 for LLVAR, 3 for LLLVAR.</summary>
    public int LengthDigits { get; }

    /// <summary>The longest value the specification allows: 19 for a PAN.</summary>
    public int MaxLength { get; }

    /// <inheritdoc/>
    public override string Read(ReadOnlySpan<byte> message, ref int offset)
    {
        var source = message[offset..];
        if (source.Length < LengthDigits)
        {
            throw new MessageFormatException(
                $"The length of the field needs {LengthDigits} bytes, and only {source.Length} came.", message.Length);
        }

        var length = 0;
        for (var i = 0; i < LengthDigits; i++)
        {
            var b = source[i];
            if (b is < (byte)'0' or > (byte)'9')
            {
                throw new MessageFormatException($"0x{b:X2} is not an ASCII digit of a length.", offset + i);
            }

            length = (length * 10) + (b - '0');
        }

        // A length beyond the specification is refused before it is used: it may be the peer's mistake, or an attack.
        if (length > MaxLength)
        {
            throw new MessageFormatException($"The length says {length}, and the field holds at most {MaxLength}.", offset);
        }

        source = source[LengthDigits..];
        if (source.Length < length)
        {
            throw new MessageFormatException(
                $"The length says {length}, and only {source.Length} bytes came.", message.Length);
        }

        var value = source[..length];
        CheckBytes(value, offset + LengthDigits);
        offset += LengthDigits + length;

        return Encoding.ASCII.GetString(value);
    }

    /// <inheritdoc/>
    public override int Write(string value, Span<byte> destination)
    {
        CheckValue(value, MaxLength);

        var total = LengthDigits + value.Length;
        if (destination.Length < total)
        {
            throw new ArgumentException($"Writing the field needs {total} bytes.", nameof(destination));
        }

        var length = value.Length.ToString($"D{LengthDigits}", CultureInfo.InvariantCulture);

        return Encoding.ASCII.GetBytes(length + value, destination);
    }
}
