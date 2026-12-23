using System.Text;
using Iso8583;

namespace Iso8583.Tests;

/// <summary>
/// Bytes from a peer may be anything. Whatever they are, reading them fails only with a MessageFormatException, with
/// either bitmap encoding.
/// </summary>
public sealed class MalformedMessageTests
{
    private const string RequestBitmap = "7238000000C08000";

    private const string RequestFields =
        "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" + "173005" + "1218" +
        "TERM0001" + "MARKET 42      " + "949";

    [Theory]
    [InlineData(BitmapEncoding.Ascii)]
    [InlineData(BitmapEncoding.Binary)]
    public void A_message_cut_short_anywhere_is_refused(BitmapEncoding encoding)
    {
        var bytes = Request(encoding);

        for (var length = 0; length < bytes.Length; length++)
        {
            var error = Should.Throw<MessageFormatException>(() => Message.Read(bytes.AsSpan(0, length), Lab(encoding)));

            error.Position.ShouldBeInRange(0, length, $"cut to {length} bytes");
        }
    }

    [Theory]
    [InlineData(BitmapEncoding.Ascii)]
    [InlineData(BitmapEncoding.Binary)]
    public void Any_byte_changed_anywhere_is_read_or_refused_never_anything_else(BitmapEncoding encoding)
    {
        var original = Request(encoding);
        byte[] replacements = [0x00, (byte)' ', (byte)'0', (byte)'9', (byte)'Z', (byte)'z', 0x7F, 0xC4, 0xFF];

        foreach (var position in Enumerable.Range(0, original.Length))
        {
            foreach (var replacement in replacements)
            {
                var bytes = (byte[])original.Clone();
                bytes[position] = replacement;

                try
                {
                    Message.Read(bytes, Lab(encoding));
                }
                catch (MessageFormatException error)
                {
                    error.Position.ShouldBeInRange(0, bytes.Length, $"0x{replacement:X2} at {position}");
                }
            }
        }
    }

    [Theory]
    [InlineData(BitmapEncoding.Ascii, 108)]
    [InlineData(BitmapEncoding.Binary, 100)]
    public void Bytes_after_the_last_field_are_refused(BitmapEncoding encoding, int position) =>
        Should.Throw<MessageFormatException>(() => Message.Read([.. Request(encoding), .. "00"u8], Lab(encoding)))
            .Position.ShouldBe(position);

    [Theory]
    [InlineData(BitmapEncoding.Ascii, "0100", "0000000000200000", 43, 14)] // field 43 is in the 11th hex digit
    [InlineData(BitmapEncoding.Binary, "0100", "0000000000200000", 43, 9)] // and in the 6th byte
    [InlineData(BitmapEncoding.Ascii, "0800", "80000000000000000000000000000001", 128, 35)] // in the secondary bitmap
    [InlineData(BitmapEncoding.Binary, "0800", "80000000000000000000000000000001", 128, 19)]
    public void A_field_the_specification_does_not_define_is_named_where_the_bitmap_has_it(
        BitmapEncoding encoding, string mti, string bitmap, int field, int position)
    {
        var error = Should.Throw<MessageFormatException>(() =>
            Message.Read(Build(encoding, mti, bitmap, string.Empty), Lab(encoding)));

        error.Message.ShouldContain($"Field {field}");
        error.Position.ShouldBe(position);
    }

    [Theory]
    [InlineData(BitmapEncoding.Ascii, 54)]
    [InlineData(BitmapEncoding.Binary, 46)]
    public void An_amount_with_a_letter_is_refused_at_the_letter(BitmapEncoding encoding, int position)
    {
        var fields = RequestFields.Replace("000000003000", "0000000030O0", StringComparison.Ordinal);

        Should.Throw<MessageFormatException>(() => Message.Read(Build(encoding, "0100", RequestBitmap, fields), Lab(encoding)))
            .Position.ShouldBe(position);
    }

    [Theory]
    [InlineData(BitmapEncoding.Ascii, 20)]
    [InlineData(BitmapEncoding.Binary, 12)]
    public void A_card_number_longer_than_19_digits_is_refused_at_its_length(BitmapEncoding encoding, int position)
    {
        var fields = RequestFields.Replace("164111111111111111", "254111111111111111", StringComparison.Ordinal);

        Should.Throw<MessageFormatException>(() => Message.Read(Build(encoding, "0100", RequestBitmap, fields), Lab(encoding)))
            .Position.ShouldBe(position);
    }

    [Theory]
    [InlineData(BitmapEncoding.Ascii)]
    [InlineData(BitmapEncoding.Binary)]
    public void Nothing_at_all_is_refused_at_byte_0(BitmapEncoding encoding) =>
        Should.Throw<MessageFormatException>(() => Message.Read([], Lab(encoding))).Position.ShouldBe(0);

    private static Specification Lab(BitmapEncoding encoding) => Specification.Lab1987.WithBitmapEncoding(encoding);

    private static byte[] Request(BitmapEncoding encoding) => Build(encoding, "0100", RequestBitmap, RequestFields);

    // The type and the fields are ASCII either way; the bitmap, given as hex digits, is written as the encoding says.
    private static byte[] Build(BitmapEncoding encoding, string mti, string bitmap, string fields) =>
    [
        .. Encoding.ASCII.GetBytes(mti),
        .. encoding == BitmapEncoding.Binary ? Convert.FromHexString(bitmap) : Encoding.ASCII.GetBytes(bitmap),
        .. Encoding.ASCII.GetBytes(fields),
    ];
}
