using System.Text;
using Iso8583;

namespace Iso8583.Tests;

public sealed class FixedFieldTests
{
    private static readonly FixedField Amount = new(FieldContent.Numeric, 12);
    private static readonly FixedField ResponseCode = new(FieldContent.Alphanumeric, 2);
    private static readonly FixedField Merchant = new(FieldContent.AlphanumericSpecial, 15);

    [Fact]
    public void A_number_is_filled_with_zeros_on_the_left() => Written(Amount, "3000").ShouldBe("000000003000");

    [Fact]
    public void A_text_is_filled_with_spaces_on_the_right() => Written(Merchant, "MARKET 42").ShouldBe("MARKET 42      ");

    [Fact]
    public void Only_the_bytes_of_the_field_are_written()
    {
        var buffer = new byte[4];

        ResponseCode.Write("51", buffer).ShouldBe(2);

        buffer.ShouldBe([(byte)'5', (byte)'1', 0, 0]);
    }

    [Fact]
    public void Reading_moves_the_offset_past_the_field()
    {
        var offset = 4;

        Amount.Read("0110000000003000949"u8, ref offset).ShouldBe("000000003000");

        offset.ShouldBe(16);
    }

    [Fact]
    public void The_zeros_of_a_number_are_kept() => ReadAt(Amount, "000000003000949"u8, 0).ShouldBe("000000003000");

    [Fact]
    public void The_spaces_that_fill_a_text_are_dropped() =>
        ReadAt(Merchant, "MARKET 42      949"u8, 0).ShouldBe("MARKET 42");

    [Fact]
    public void A_blank_text_is_read_and_written_as_an_empty_one()
    {
        var offset = 0;

        ResponseCode.Read("  "u8, ref offset).ShouldBe("");
        offset.ShouldBe(2);
        Written(ResponseCode, "").ShouldBe("  ");
    }

    [Theory]
    [InlineData("1234567890123")] // one digit too many: never cut
    [InlineData("30,00")]
    [InlineData("-3000")]
    [InlineData("")]
    [InlineData("٣٠٠٠")]
    public void A_value_that_is_not_an_amount_is_not_written(string value) =>
        Should.Throw<ArgumentException>(() => Amount.Write(value, new byte[12]));

    [Theory]
    [InlineData("İŞYERİ")]
    [InlineData("A\tB")]
    public void A_text_outside_printable_ascii_is_not_written(string value) =>
        Should.Throw<ArgumentException>(() => Merchant.Write(value, new byte[15]));

    [Fact]
    public void A_sign_does_not_belong_in_an_alphanumeric_field() =>
        Should.Throw<ArgumentException>(() => ResponseCode.Write("5*", new byte[2]));

    [Fact]
    public void Writing_needs_the_whole_length() =>
        Should.Throw<ArgumentException>(() => Amount.Write("3000", new byte[11]));

    [Theory]
    [InlineData("0110000000003O00", 13)] // the letter O, not a zero
    [InlineData("0110        3000", 4)] // spaces do not fill a number
    [InlineData("011000000000", 12)] // the message ends in the field
    public void What_cannot_be_read_is_named_by_its_position_in_the_message(string message, int position) =>
        Should.Throw<MessageFormatException>(() => ReadAt(Amount, Encoding.ASCII.GetBytes(message), 4))
            .Position.ShouldBe(position);

    [Fact]
    public void A_space_inside_an_alphanumeric_field_does_not_fill_it() =>
        Should.Throw<MessageFormatException>(() => ReadAt(ResponseCode, " 5"u8, 0)).Position.ShouldBe(0);

    [Fact]
    public void A_byte_outside_ascii_is_refused_in_a_text() =>
        Should.Throw<MessageFormatException>(() => ReadAt(Merchant, "MARKET \u00C7ARSI  "u8, 0)).Position.ShouldBe(7);

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void A_field_has_a_length(int length) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new FixedField(FieldContent.Numeric, length));

    [Fact]
    public void Two_fields_written_the_same_way_are_equal() =>
        new FixedField(FieldContent.Numeric, 12).ShouldBe(Amount);

    private static string ReadAt(FieldDefinition field, ReadOnlySpan<byte> message, int offset) =>
        field.Read(message, ref offset);

    private static string Written(FixedField field, string value)
    {
        var buffer = new byte[field.Length];
        field.Write(value, buffer).ShouldBe(field.Length);

        return Encoding.ASCII.GetString(buffer);
    }
}
