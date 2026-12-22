using System.Text;
using Iso8583;

namespace Iso8583.Tests;

/// <summary>Bytes from a peer may be anything. Whatever they are, reading them fails only with a MessageFormatException.</summary>
public sealed class MalformedMessageTests
{
    private const string Request =
        "0100" + "7238000000C08000" + "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" +
        "173005" + "1218" + "TERM0001" + "MARKET 42      " + "949";

    private static readonly Specification Lab = Specification.Lab1987;

    [Fact]
    public void A_message_cut_short_anywhere_is_refused()
    {
        var bytes = Ascii(Request);

        for (var length = 0; length < bytes.Length; length++)
        {
            var error = Should.Throw<MessageFormatException>(() => Message.Read(bytes.AsSpan(0, length), Lab));

            error.Position.ShouldBeInRange(0, length, $"cut to {length} bytes");
        }
    }

    [Fact]
    public void Any_byte_changed_anywhere_is_read_or_refused_never_anything_else()
    {
        var original = Ascii(Request);
        byte[] replacements = [0x00, (byte)' ', (byte)'0', (byte)'9', (byte)'Z', (byte)'z', 0x7F, 0xC4, 0xFF];

        foreach (var position in Enumerable.Range(0, original.Length))
        {
            foreach (var replacement in replacements)
            {
                var bytes = (byte[])original.Clone();
                bytes[position] = replacement;

                try
                {
                    Message.Read(bytes, Lab);
                }
                catch (MessageFormatException error)
                {
                    error.Position.ShouldBeInRange(0, bytes.Length, $"0x{replacement:X2} at {position}");
                }
            }
        }
    }

    [Fact]
    public void Bytes_after_the_last_field_are_refused() =>
        Should.Throw<MessageFormatException>(() => Message.Read(Ascii(Request + "00"), Lab)).Position.ShouldBe(108);

    [Theory]
    [InlineData("0100" + "0000000000200000", 43, 14)] // field 43 is in the 11th hex digit
    [InlineData("0800" + "8000000000000000" + "0000000000000001", 128, 35)] // field 128, in the secondary bitmap
    public void A_field_the_specification_does_not_define_is_named_where_the_bitmap_has_it(
        string message, int field, int position)
    {
        var error = Should.Throw<MessageFormatException>(() => Message.Read(Ascii(message), Lab));

        error.Message.ShouldContain($"Field {field}");
        error.Position.ShouldBe(position);
    }

    [Fact]
    public void An_amount_with_a_letter_is_refused_at_the_letter()
    {
        var text = Request.Replace("000000003000", "0000000030O0", StringComparison.Ordinal);

        Should.Throw<MessageFormatException>(() => Message.Read(Ascii(text), Lab)).Position.ShouldBe(54);
    }

    [Fact]
    public void A_card_number_longer_than_19_digits_is_refused_at_its_length() =>
        Should.Throw<MessageFormatException>(() =>
                Message.Read(Ascii(Request.Replace("164111111111111111", "254111111111111111", StringComparison.Ordinal)), Lab))
            .Position.ShouldBe(20);

    [Fact]
    public void Nothing_at_all_is_refused_at_byte_0() =>
        Should.Throw<MessageFormatException>(() => Message.Read([], Lab)).Position.ShouldBe(0);

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
}
