using System.Text;
using Iso8583;

namespace Iso8583.Tests;

public sealed class BitmapTests
{
    // 0800, then the fields 1, 7, 11 and 70 as 16 bytes.
    private static readonly byte[] BinaryEcho =
        [.. "0800"u8, 0x82, 0x20, 0, 0, 0, 0, 0, 0, 0x04, 0, 0, 0, 0, 0, 0, 0];

    // Worked out by hand: each hex digit is four fields, the leftmost first.
    [Theory]
    [InlineData("4000000000000000", new[] { 2 })]
    [InlineData("0000000000000001", new[] { 64 })]
    [InlineData("0000000100000000", new[] { 32 })]
    [InlineData("0000000080000000", new[] { 33 })]
    [InlineData("322000000E808000", new[] { 3, 4, 7, 11, 37, 38, 39, 41, 49 })]
    [InlineData("7238000000C08000", new[] { 2, 3, 4, 7, 11, 12, 13, 41, 42, 49 })]
    public void The_leftmost_bit_is_field_1(string hex, int[] fields)
    {
        Bitmap.Of(fields).ToString().ShouldBe(hex);
        Read(hex).Fields.ShouldBe(fields);
    }

    // Field 1 is set by Of itself, as soon as one field is above 64.
    [Theory]
    [InlineData("82200000000000000400000000000000", new[] { 7, 11, 70 })]
    [InlineData("80000000000000004000000000000000", new[] { 66 })]
    [InlineData("80000000000000000000000000000001", new[] { 128 })]
    [InlineData("C0000000000000000000000000000001", new[] { 2, 128 })]
    public void Fields_above_64_need_the_secondary_bitmap(string hex, int[] fields)
    {
        Bitmap.Of(fields).ToString().ShouldBe(hex);
        Read(hex).Fields.ShouldBe(fields);
    }

    [Fact]
    public void Fields_come_in_the_order_of_the_message_however_they_were_given() =>
        Bitmap.Of(70, 49, 3, 11, 3).Fields.ShouldBe([3, 11, 49, 70]);

    [Fact]
    public void It_says_which_fields_are_there()
    {
        var bitmap = Bitmap.Of(39, 70);

        bitmap.Contains(39).ShouldBeTrue();
        bitmap.Contains(70).ShouldBeTrue();
        bitmap.Contains(38).ShouldBeFalse();
        bitmap.Contains(102).ShouldBeFalse();
    }

    [Theory]
    [InlineData(new[] { 3, 4 }, BitmapEncoding.Ascii, 16)]
    [InlineData(new[] { 3, 70 }, BitmapEncoding.Ascii, 32)]
    [InlineData(new int[0], BitmapEncoding.Ascii, 16)]
    [InlineData(new[] { 3, 4 }, BitmapEncoding.Binary, 8)]
    [InlineData(new[] { 3, 70 }, BitmapEncoding.Binary, 16)]
    public void Its_length_depends_on_the_fields_and_the_encoding(int[] fields, BitmapEncoding encoding, int length) =>
        Bitmap.Of(fields).LengthIn(encoding).ShouldBe(length);

    [Theory]
    [InlineData(0)]
    [InlineData(1)] // says that the secondary bitmap follows; Of sets it
    [InlineData(65)] // would say that a third bitmap follows
    [InlineData(129)] // a shift by -1 is a shift by 127: without a check this is field 1
    [InlineData(-5)]
    public void Only_data_fields_can_be_asked_for(int field)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Bitmap.Of(field));
        Should.Throw<ArgumentOutOfRangeException>(() => default(Bitmap).Contains(field));
    }

    [Fact]
    public void It_is_written_as_ascii_hex_digits()
    {
        var buffer = new byte[34];

        var written = Bitmap.Of(7, 11, 70).WriteTo(buffer, BitmapEncoding.Ascii);

        written.ShouldBe(32);
        buffer.ShouldBe([.. "82200000000000000400000000000000"u8, 0, 0]);
    }

    [Fact]
    public void Writing_needs_the_whole_length()
    {
        Should.Throw<ArgumentException>(() => default(Bitmap).WriteTo(new byte[15], BitmapEncoding.Ascii));
        Should.Throw<ArgumentException>(() => Bitmap.Of(70).WriteTo(new byte[31], BitmapEncoding.Ascii));
        Should.Throw<ArgumentException>(() => default(Bitmap).WriteTo(new byte[7], BitmapEncoding.Binary));
        Should.Throw<ArgumentException>(() => Bitmap.Of(70).WriteTo(new byte[15], BitmapEncoding.Binary));
    }

    [Fact]
    public void Lower_case_hex_is_read_too() => Read("322000000e808000").ShouldBe(Read("322000000E808000"));

    [Fact]
    public void It_is_read_from_the_offset() =>
        Bitmap.Read("080082200000000000000400000000000000"u8, 4, BitmapEncoding.Ascii).Fields.ShouldBe([7, 11, 70]);

    [Theory]
    [InlineData("011032200000GE808000", 12)]
    [InlineData("0110322000000E80800 ", 19)]
    [InlineData("08008220000000000000040000000000000Z", 35)] // in the secondary bitmap
    public void A_byte_that_is_not_hex_is_named_by_its_position_in_the_message(string message, int position) =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read(Ascii(message), 4, BitmapEncoding.Ascii)).Position.ShouldBe(position);

    [Theory]
    [InlineData("0110322000000E80800")]
    [InlineData("080082200000000000000400")] // the secondary bitmap is cut short
    public void A_message_that_ends_inside_a_bitmap_is_refused(string message) =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read(Ascii(message), 4, BitmapEncoding.Ascii)).Position.ShouldBe(message.Length);

    [Fact]
    public void A_third_bitmap_is_refused_rather_than_read_as_data() =>
        Should.Throw<MessageFormatException>(() =>
                Bitmap.Read("080082200000000000008000000000000000"u8, 4, BitmapEncoding.Ascii))
            .Position.ShouldBe(20);

    // The same bits as bytes. A hex digit is half a byte, so the bitmap's bytes are its hex digits taken two by two.
    [Theory]
    [InlineData("322000000E808000")]
    [InlineData("7238000000C08000")]
    [InlineData("82200000000000000400000000000000")]
    [InlineData("C0000000000000000000000000000001")]
    public void A_binary_bitmap_is_the_same_bits_written_as_bytes(string hex)
    {
        var bytes = Convert.FromHexString(hex);
        var buffer = new byte[bytes.Length];

        Bitmap.Read(bytes, 0, BitmapEncoding.Binary).ShouldBe(Read(hex));
        Read(hex).WriteTo(buffer, BitmapEncoding.Binary).ShouldBe(bytes.Length);
        buffer.ShouldBe(bytes);
    }

    [Fact]
    public void The_first_binary_byte_holds_the_fields_1_to_8() =>
        Bitmap.Read([0b0111_0010, 0b0011_1000, 0, 0, 0, 0b1100_0000, 0b1000_0000, 0], 0, BitmapEncoding.Binary)
            .Fields.ShouldBe([2, 3, 4, 7, 11, 12, 13, 41, 42, 49]);

    // 0x7F and 0xFF are not hex digits, but as bits they are the fields 2 to 16.
    [Fact]
    public void Any_byte_can_be_in_a_binary_bitmap() =>
        Bitmap.Read([0x7F, 0xFF, 0, 0, 0, 0, 0, 0], 0, BitmapEncoding.Binary).Fields.ShouldBe(Enumerable.Range(2, 15));

    [Fact]
    public void The_log_shows_hex_digits_whatever_the_encoding() =>
        Bitmap.Read(BinaryEcho, 4, BitmapEncoding.Binary).ToString().ShouldBe("82200000000000000400000000000000");

    [Fact]
    public void A_binary_bitmap_is_read_from_the_offset() =>
        Bitmap.Read(BinaryEcho, 4, BitmapEncoding.Binary).Fields.ShouldBe([7, 11, 70]);

    [Theory]
    [InlineData(10)] // inside the primary bitmap
    [InlineData(17)] // inside the secondary bitmap
    public void A_message_that_ends_inside_a_binary_bitmap_is_refused(int length) =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read(BinaryEcho.AsSpan(0, length), 4, BitmapEncoding.Binary))
            .Position.ShouldBe(length);

    [Fact]
    public void A_third_binary_bitmap_is_refused() =>
        Should.Throw<MessageFormatException>(() =>
                Bitmap.Read([.. "0800"u8, 0x80, 0, 0, 0, 0, 0, 0, 0, 0x80, 0, 0, 0, 0, 0, 0, 0], 4, BitmapEncoding.Binary))
            .Position.ShouldBe(12);

    [Fact]
    public void Only_the_two_encodings_are_known()
    {
        const BitmapEncoding unknown = (BitmapEncoding)2;

        Should.Throw<ArgumentOutOfRangeException>(() => Bitmap.Read(new byte[32], 0, unknown));
        Should.Throw<ArgumentOutOfRangeException>(() => default(Bitmap).WriteTo(new byte[32], unknown));
        Should.Throw<ArgumentOutOfRangeException>(() => default(Bitmap).LengthIn(unknown));
    }

    private static Bitmap Read(string hex) => Bitmap.Read(Ascii(hex), 0, BitmapEncoding.Ascii);

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
}
