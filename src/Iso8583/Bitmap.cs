using System.Buffers.Binary;
using System.Text;

namespace Iso8583;

/// <summary>
/// Which fields a message carries: the primary bitmap for the fields 1 to 64 and, when field 1 is set, a secondary
/// bitmap for 65 to 128. The leftmost bit is the lowest field. How the bits are written, as hex digits or as bytes,
/// is a <see cref="BitmapEncoding"/>; the fields they name are the same either way.
/// </summary>
/// <remarks>
/// Fields 1 and 65 are not data. Field 1 says that the secondary bitmap follows, and <see cref="Of"/> sets it by
/// itself. Field 65 would say that a third bitmap follows; that is not read, and such a message is refused.
/// <c>default</c> is a bitmap with no fields.
/// </remarks>
public readonly record struct Bitmap
{
    private const int FirstField = 2;
    private const int LastField = 128;
    private const int TertiaryField = 65;

    private static readonly UInt128 SecondaryFollows = UInt128.One << 127;
    private static readonly UInt128 TertiaryFollows = UInt128.One << 63;
    private static readonly UInt128 SecondaryFields = ulong.MaxValue;

    // The primary bitmap is the upper 64 bits, the secondary the lower 64.
    private readonly UInt128 _bits;

    private Bitmap(UInt128 bits) => _bits = bits;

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

    /// <summary>
    /// The number of bytes the bitmap takes: 16 hex digits or 8 bytes, twice that when a secondary bitmap follows.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not one of <see cref="BitmapEncoding"/>.</exception>
    public int LengthIn(BitmapEncoding encoding) => (HasSecondary ? 2 : 1) * HalfLength(encoding);

    /// <summary>Reads the bitmap that starts at <paramref name="offset"/>, and the secondary one if it follows.</summary>
    /// <exception cref="MessageFormatException">
    /// The message ends inside a bitmap, an ASCII byte is not a hex digit, or a third bitmap follows.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not one of <see cref="BitmapEncoding"/>.</exception>
    public static Bitmap Read(ReadOnlySpan<byte> message, int offset, BitmapEncoding encoding)
    {
        var half = HalfLength(encoding);

        var bits = (UInt128)ReadHalf(message, offset, encoding) << 64;
        if ((bits & SecondaryFollows) != UInt128.Zero)
        {
            bits |= ReadHalf(message, offset + half, encoding);
            if ((bits & TertiaryFollows) != UInt128.Zero)
            {
                throw new MessageFormatException("A third bitmap follows (field 65), and it is not read.", offset + half);
            }
        }

        return new Bitmap(bits);
    }

    /// <summary>Writes the bitmap, and the secondary one if it follows. Hex digits are written in upper case.</summary>
    /// <returns>The number of bytes written, <see cref="LengthIn"/>.</returns>
    /// <exception cref="ArgumentException">The destination is shorter than <see cref="LengthIn"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not one of <see cref="BitmapEncoding"/>.</exception>
    public int WriteTo(Span<byte> destination, BitmapEncoding encoding)
    {
        var length = LengthIn(encoding);
        if (destination.Length < length)
        {
            throw new ArgumentException($"Writing this bitmap needs {length} bytes.", nameof(destination));
        }

        WriteHalf((ulong)(_bits >> 64), destination, encoding);
        if (HasSecondary)
        {
            WriteHalf((ulong)_bits, destination[HalfLength(encoding)..], encoding);
        }

        return length;
    }

    /// <summary>The bitmap as hex digits, whatever the encoding on the wire: that is how people read it.</summary>
    public override string ToString()
    {
        Span<byte> buffer = stackalloc byte[32];

        return Encoding.ASCII.GetString(buffer[..WriteTo(buffer, BitmapEncoding.Ascii)]);
    }

    /// <summary>A field that can carry data: 2 to 128, except 65.</summary>
    internal static bool IsDataField(int number) => number is >= FirstField and <= LastField and not TertiaryField;

    /// <summary>Where, counted from the start of the bitmap, the byte that carries the field's bit is.</summary>
    internal static int PositionOf(int field, BitmapEncoding encoding) =>
        (field - 1) / (64 / HalfLength(encoding));

    // C# takes the shift count of a UInt128 modulo 128, so without the check field 129 would quietly be field 1.
    private static UInt128 BitOf(int field)
    {
        if (!IsDataField(field))
        {
            throw new ArgumentOutOfRangeException(nameof(field), field, "A data field is between 2 and 128, and is not 65.");
        }

        return UInt128.One << (LastField - field);
    }

    // The bytes that 64 fields take.
    private static int HalfLength(BitmapEncoding encoding) => encoding switch
    {
        BitmapEncoding.Ascii => 16,
        BitmapEncoding.Binary => 8,
        _ => throw new ArgumentOutOfRangeException(nameof(encoding), encoding, "Not a bitmap encoding."),
    };

    private static ulong ReadHalf(ReadOnlySpan<byte> message, int offset, BitmapEncoding encoding)
    {
        var length = HalfLength(encoding);
        var source = message[offset..];
        if (source.Length < length)
        {
            throw new MessageFormatException(
                $"A bitmap needs {length} bytes, and only {source.Length} came.", message.Length);
        }

        // Any eight bytes are a binary bitmap. The first byte holds the fields 1 to 8, so it is the high byte.
        return encoding == BitmapEncoding.Binary
            ? BinaryPrimitives.ReadUInt64BigEndian(source)
            : ReadHex(source[..length], offset);
    }

    private static ulong ReadHex(ReadOnlySpan<byte> source, int offset)
    {
        var bits = 0UL;
        for (var i = 0; i < source.Length; i++)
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

    private static void WriteHalf(ulong bits, Span<byte> destination, BitmapEncoding encoding)
    {
        if (encoding == BitmapEncoding.Binary)
        {
            BinaryPrimitives.WriteUInt64BigEndian(destination, bits);
            return;
        }

        for (var i = HalfLength(encoding) - 1; i >= 0; i--)
        {
            destination[i] = "0123456789ABCDEF"u8[(int)(bits & 0xF)];
            bits >>= 4;
        }
    }
}
