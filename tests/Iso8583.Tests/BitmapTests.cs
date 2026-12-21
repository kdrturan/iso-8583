using Iso8583;

namespace Iso8583.Tests;

public sealed class BitmapTests
{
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

    [Fact]
    public void Fields_come_in_the_order_of_the_message_however_they_were_given() =>
        Bitmap.Of(49, 3, 11, 3).Fields.ShouldBe([3, 11, 49]);

    [Fact]
    public void It_says_which_fields_are_there()
    {
        var bitmap = Bitmap.Of(39);

        bitmap.Contains(39).ShouldBeTrue();
        bitmap.Contains(38).ShouldBeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)] // the secondary bitmap, not data
    [InlineData(65)] // a shift by -1 is a shift by 63: without a check this is field 1
    [InlineData(-5)]
    public void Only_the_fields_2_to_64_can_be_asked_for(int field)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => Bitmap.Of(field));
        Should.Throw<ArgumentOutOfRangeException>(() => default(Bitmap).Contains(field));
    }

    [Fact]
    public void It_is_written_as_sixteen_ascii_hex_digits()
    {
        var buffer = new byte[18];

        var written = Bitmap.Of(3, 4, 7, 11, 37, 38, 39, 41, 49).WriteTo(buffer);

        written.ShouldBe(16);
        buffer.ShouldBe([.. "322000000E808000"u8, 0, 0]);
    }

    [Fact]
    public void Writing_needs_sixteen_bytes() =>
        Should.Throw<ArgumentException>(() => default(Bitmap).WriteTo(new byte[15]));

    [Fact]
    public void Lower_case_hex_is_read_too() => Read("322000000e808000").ShouldBe(Read("322000000E808000"));

    [Fact]
    public void It_is_read_from_the_offset() =>
        Bitmap.Read("0110322000000E808000000000"u8, 4).ToString().ShouldBe("322000000E808000");

    [Theory]
    [InlineData("011032200000GE808000", 12)]
    [InlineData("0110322000000E80800 ", 19)]
    public void A_byte_that_is_not_hex_is_named_by_its_position_in_the_message(string message, int position) =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read(Ascii(message), 4)).Position.ShouldBe(position);

    [Fact]
    public void Too_few_bytes_are_refused() =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read("0110322000000E80800"u8, 4)).Position.ShouldBe(19);

    [Fact]
    public void A_secondary_bitmap_is_refused_rather_than_read_as_data() =>
        Should.Throw<MessageFormatException>(() => Bitmap.Read("08008220000000000000"u8, 4)).Position.ShouldBe(4);

    private static Bitmap Read(string hex) => Bitmap.Read(Ascii(hex), 0);

    private static byte[] Ascii(string text) => System.Text.Encoding.ASCII.GetBytes(text);
}
