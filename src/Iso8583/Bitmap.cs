using System.Text;

namespace Iso8583;

/// <summary>
/// Which fields a message carries: the primary bitmap for the fields 1 to 64 and, when field 1 is set, a secondary
/// bitmap for 65 to 128. Each is sixteen ASCII hex digits, the leftmost bit being the lowest field.
/// </summary>
/// <remarks>
/// Fields 1 and 65 are not data. Field 1 says that the secondary bitmap follows, and <see cref="Of"/> sets it by
/// itself. Field 65 would say that a third bitmap follows; that is not read, and such a message is refused.
/// <c>default</c> is a bitmap with no fields.
/// </remarks>
public readonly record struct Bitmap
{
    private const int HalfLength = 16;
    private const int FirstField = 2;
    private const int LastField = 128;
    private const int TertiaryField = 65;

    private static readonly UInt128 SecondaryFollows = UInt128.One << 127;
    private static readonly UInt128 TertiaryFollows = UInt128.One << 63;
    private static readonly UInt128 SecondaryFields = ulong.MaxValue;

    // The primary bitmap is the upper 64 bits, the secondary the lower 64.
    private readonly UInt128 _bits;

    private Bitmap(UInt128 bits) => _bits = bits;

    /// <summary>16 bytes, or 32 when a secondary bitmap follows.</summary>
    public int Length => HasSecondary ? 2 * HalfLength : HalfLength;

    /// <summary>The fields that are present, in the order in which the message carries them.</summary>
    public IReadOnlyList<int> Fields
    {
        get
        {
            var fields = new List<int>();
            for (var number = FirstField; number <= LastField; number++)
            {
                if (IsDataField(number) && Contains(number))
                {
                    fields.Add(number);
                }
            }

            return fields;
        }
    }

    private bool HasSecondary => (_bits & SecondaryFollows) != UInt128.Zero;

    /// <summary>The bitmap of a message that carries these fields, given in any order.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A field is not between 2 and 128, or is 65.</exception>
    public static Bitmap Of(params ReadOnlySpan<int> fields)
    {
        var bits = UInt128.Zero;
        foreach (var field in fields)
        {
            bits |= BitOf(field);
        }

        if ((bits & SecondaryFields) != UInt128.Zero)
        {
            bits |= SecondaryFollows;
        }

        return new Bitmap(bits);
    }

    /// <exception cref="ArgumentOutOfRangeException">The field is not between 2 and 128, or is 65.</exception>
    public bool Contains(int field) => (_bits & BitOf(field)) != UInt128.Zero;

    /// <summary>Reads the bitmap that starts at <paramref name="offset"/>, and the secondary one if it follows.</summary>
    /// <exception cref="MessageFormatException">
    /// The message ends inside a bitmap, a byte is not a hex digit, or a third bitmap follows.
    /// </exception>
    public static Bitmap Read(ReadOnlySpan<byte> message, int offset)
    {
        var bits = (UInt128)ReadHalf(message, offset) << 64;
        if ((bits & SecondaryFollows) != UInt128.Zero)
        {
            bits |= ReadHalf(message, offset + HalfLength);
            if ((bits & TertiaryFollows) != UInt128.Zero)
            {
                throw new MessageFormatException("A third bitmap follows (field 65), and it is not read.", offset + HalfLength);
            }
        }

        return new Bitmap(bits);
    }

    /// <summary>Writes the hex digits, in upper case: 16, or 32 with the secondary bitmap.</summary>
    /// <returns>The number of bytes written, <see cref="Length"/>.</returns>
    /// <exception cref="ArgumentException">The destination is shorter than <see cref="Length"/>.</exception>
    public int WriteTo(Span<byte> destination)
    {
        if (destination.Length < Length)
        {
            throw new ArgumentException($"Writing this bitmap needs {Length} bytes.", nameof(destination));
        }

        WriteHalf((ulong)(_bits >> 64), destination);
        if (HasSecondary)
        {
            WriteHalf((ulong)_bits, destination[HalfLength..]);
        }

        return Length;
    }

    public override string ToString()
    {
        Span<byte> buffer = stackalloc byte[2 * HalfLength];

        return Encoding.ASCII.GetString(buffer[..WriteTo(buffer)]);
    }

    /// <summary>A field that can carry data: 2 to 128, except 65.</summary>
    internal static bool IsDataField(int number) => number is >= FirstField and <= LastField and not TertiaryField;

    // C# takes the shift count of a UInt128 modulo 128, so without the check field 129 would quietly be field 1.
    private static UInt128 BitOf(int field)
    {
        if (!IsDataField(field))
        {
            throw new ArgumentOutOfRangeException(nameof(field), field, "A data field is between 2 and 128, and is not 65.");
        }

        return UInt128.One << (LastField - field);
    }

    private static ulong ReadHalf(ReadOnlySpan<byte> message, int offset)
    {
        var source = message[offset..];
        if (source.Length < HalfLength)
        {
            throw new MessageFormatException(
                $"A bitmap needs {HalfLength} bytes, and only {source.Length} came.", message.Length);
        }

        var bits = 0UL;
        for (var i = 0; i < HalfLength; i++)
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

        return bits;
    }

    private static void WriteHalf(ulong bits, Span<byte> destination)
    {
        for (var i = HalfLength - 1; i >= 0; i--)
        {
            destination[i] = "0123456789ABCDEF"u8[(int)(bits & 0xF)];
            bits >>= 4;
        }
    }
}
