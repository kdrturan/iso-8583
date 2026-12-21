namespace Iso8583;

/// <summary>
/// The primary bitmap: 64 bits that say which of the fields 1 to 64 the message carries, the leftmost bit being
/// field 1. On the wire it is sixteen ASCII hex digits, right after the message type indicator.
/// </summary>
/// <remarks>
/// Field 1 is not data: its bit says that a secondary bitmap follows, for the fields 65 to 128. That is not read
/// yet, and such a message is refused: its second bitmap would be taken for the first field.
/// <c>default</c> is a bitmap with no fields.
/// </remarks>
public readonly record struct Bitmap
{
    /// <summary>Sixteen hex digits, four bits each.</summary>
    public const int Length = 16;

    private const int FirstField = 2;
    private const int LastField = 64;
    private const ulong SecondaryFollows = 1UL << 63;

    private readonly ulong _bits;

    private Bitmap(ulong bits) => _bits = bits;

    /// <summary>The fields that are present, in the order in which the message carries them.</summary>
    public IReadOnlyList<int> Fields
    {
        get
        {
            var fields = new List<int>();
            for (var number = FirstField; number <= LastField; number++)
            {
                if (Contains(number))
                {
                    fields.Add(number);
                }
            }

            return fields;
        }
    }

    /// <summary>The bitmap of a message that carries these fields, given in any order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A field is not between 2 and 64.</exception>
    public static Bitmap Of(params ReadOnlySpan<int> fields)
    {
        var bits = 0UL;
        foreach (var field in fields)
        {
            bits |= BitOf(field);
        }

        return new Bitmap(bits);
    }

    /// <exception cref="ArgumentOutOfRangeException">The field is not between 2 and 64.</exception>
    public bool Contains(int field) => (_bits & BitOf(field)) != 0;

    /// <summary>Reads the sixteen hex digits that start at <paramref name="offset"/>.</summary>
    /// <exception cref="MessageFormatException">
    /// There are fewer than sixteen bytes, one of them is not a hex digit, or a secondary bitmap follows.
    /// </exception>
    public static Bitmap Read(ReadOnlySpan<byte> message, int offset)
    {
        var source = message[offset..];
        if (source.Length < Length)
        {
            throw new MessageFormatException(
                $"A bitmap needs {Length} bytes, and only {source.Length} came.", message.Length);
        }

        var bits = 0UL;
        for (var i = 0; i < Length; i++)
        {
            var b = source[i];
            var digit = b switch
            {
                >= (byte)'0' and <= (byte)'9' => b - '0',
                >= (byte)'A' and <= (byte)'F' => b - 'A' + 10,
                >= (byte)'a' and <= (byte)'f' => b - 'a' + 10,
                _ => throw new MessageFormatException($"0x{b:X2} is not an ASCII hex digit.", offset + i),
            };

            bits = (bits << 4) | (uint)digit;
        }

        if ((bits & SecondaryFollows) != 0)
        {
            throw new MessageFormatException("A secondary bitmap follows, and it is not read yet.", offset);
        }

        return new Bitmap(bits);
    }

    /// <summary>Writes the sixteen hex digits, in upper case.</summary>
    /// <returns>The number of bytes written, always <see cref="Length"/>.</returns>
    /// <exception cref="ArgumentException">The destination is shorter than sixteen bytes.</exception>
    public int WriteTo(Span<byte> destination)
    {
        if (destination.Length < Length)
        {
            throw new ArgumentException($"Writing a bitmap needs {Length} bytes.", nameof(destination));
        }

        var bits = _bits;
        for (var i = Length - 1; i >= 0; i--)
        {
            destination[i] = "0123456789ABCDEF"u8[(int)(bits & 0xF)];
            bits >>= 4;
        }

        return Length;
    }

    public override string ToString() => _bits.ToString("X16", System.Globalization.CultureInfo.InvariantCulture);

    // C# takes a shift count modulo 64, so without the check field 65 would quietly be field 1.
    private static ulong BitOf(int field)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(field, FirstField);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(field, LastField);

        return 1UL << (LastField - field);
    }
}
