using System.Text;
using Iso8583;

namespace Iso8583.Tests;

public sealed class VariableFieldTests
{
    // n..19: up to 19 digits, the length in two.
    private static readonly VariableField Pan = new(FieldContent.Numeric, 2, 19);
    private static readonly VariableField Text = new(FieldContent.AlphanumericSpecial, 3, 999);

    [Theory]
    [InlineData("4111111111111111", "164111111111111111")]
    [InlineData("4111111111111111111", "194111111111111111111")]
    [InlineData("411111111111", "12411111111111")]
    public void The_length_comes_first(string pan, string written) => Written(Pan, pan).ShouldBe(written);

    [Fact]
    public void Lllvar_has_three_length_digits() => Written(Text, "MARKET 42").ShouldBe("009MARKET 42");

    [Fact]
    public void Nothing_is_filled_or_dropped() => Written(Text, "  A  ").ShouldBe("005  A  ");

    [Fact]
    public void Reading_moves_the_offset_past_the_length_and_the_value()
    {
        var offset = 20;
        var message = Encoding.ASCII.GetBytes("0100" + "7238000000C08000" + "164111111111111111" + "000000");

        Pan.Read(message, ref offset).ShouldBe("4111111111111111");

        offset.ShouldBe(38);
    }

    [Fact]
    public void Two_values_of_different_lengths_follow_each_other()
    {
        var bytes = Encoding.ASCII.GetBytes("164111111111111111" + "12411111111111" + "949");
        var offset = 0;

        Pan.Read(bytes, ref offset).ShouldBe("4111111111111111");
        Pan.Read(bytes, ref offset).ShouldBe("411111111111");
        offset.ShouldBe(32);
    }

    [Fact]
    public void An_empty_value_is_only_its_length()
    {
        var offset = 0;

        Text.Read("000"u8, ref offset).ShouldBe("");
        offset.ShouldBe(3);
        Written(Text, "").ShouldBe("000");
    }

    [Theory]
    [InlineData("41111111111111111111")] // 20 digits: never cut
    [InlineData("4111 1111 1111 1111")]
    public void A_value_the_field_cannot_hold_is_not_written(string pan) =>
        Should.Throw<ArgumentException>(() => Pan.Write(pan, new byte[30]));

    [Fact]
    public void Writing_needs_the_length_and_the_value() =>
        Should.Throw<ArgumentException>(() => Pan.Write("4111111111111111", new byte[17]));

    [Theory]
    [InlineData("1A4111111111111111", 1)] // not a length
    [InlineData("254111111111111111111111111", 0)] // longer than the specification allows
    [InlineData("1641111111", 10)] // the message ends in the value
    [InlineData("1", 1)] // the message ends in the length
    [InlineData("0441X1", 4)] // a letter in a number
    public void What_cannot_be_read_is_named_by_its_position(string message, int position) =>
        Should.Throw<MessageFormatException>(() => ReadAt(Pan, Encoding.ASCII.GetBytes(message), 0))
            .Position.ShouldBe(position);

    [Fact]
    public void A_length_beyond_the_specification_is_refused_before_it_is_used() =>
        Should.Throw<MessageFormatException>(() => ReadAt(Pan, "99"u8, 0)).Position.ShouldBe(0);

    [Theory]
    [InlineData(1, 9)]
    [InlineData(4, 19)]
    [InlineData(2, 0)]
    [InlineData(2, 100)] // two digits cannot say 100
    [InlineData(3, 1000)]
    public void The_length_digits_and_the_maximum_must_agree(int lengthDigits, int maxLength) =>
        Should.Throw<ArgumentOutOfRangeException>(() => new VariableField(FieldContent.Numeric, lengthDigits, maxLength));

    private static string ReadAt(FieldDefinition field, ReadOnlySpan<byte> message, int offset) =>
        field.Read(message, ref offset);

    private static string Written(VariableField field, string value)
    {
        var buffer = new byte[field.LengthDigits + value.Length];
        field.Write(value, buffer).ShouldBe(buffer.Length);

        return Encoding.ASCII.GetString(buffer);
    }
}
