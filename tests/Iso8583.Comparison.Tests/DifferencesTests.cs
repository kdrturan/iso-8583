using NetCore8583;
using NetCore8583.Extensions;

namespace Iso8583.Comparison.Tests;

/// <summary>Where the two codecs part ways. Each test shows what they do, then what we do.</summary>
public sealed class DifferencesTests
{
    private static readonly Specification Lab = Specification.Lab1987;

    [Fact]
    public void Bytes_after_the_last_field()
    {
        var bytes = Samples.Bytes(Samples.Request + "00");

        Theirs.Read(bytes).GetField(49).ToString().ShouldBe("949");
        Should.Throw<MessageFormatException>(() => Message.Read(bytes, Lab)).Position.ShouldBe(108);
    }

    [Fact]
    public void A_letter_in_the_amount()
    {
        var bytes = Samples.Bytes(Samples.Request.Replace("000000003000", "0000000030O0", StringComparison.Ordinal));

        Theirs.Read(bytes).GetField(4).ToString().ShouldBe("0000000030O0");
        Should.Throw<MessageFormatException>(() => Message.Read(bytes, Lab)).Position.ShouldBe(54);
    }

    [Fact]
    public void A_PAN_longer_than_19_digits()
    {
        var bytes = Samples.Bytes(Samples.Request.Replace("164111111111111111", "25" + new string('4', 25), StringComparison.Ordinal));

        Theirs.Read(bytes).GetField(2).ToString().Length.ShouldBe(25);
        Should.Throw<MessageFormatException>(() => Message.Read(bytes, Lab)).Message.ShouldContain("at most 19");
    }

    [Fact]
    public void A_length_that_runs_past_the_PAN()
    {
        // The length says 25, and 16 digits follow: the field takes 9 bytes of the fields after it.
        var bytes = Samples.Bytes(Samples.Request.Replace("164111111111111111", "254111111111111111", StringComparison.Ordinal));

        Should.Throw<ParseException>(() => Theirs.Read(bytes)).Message.ShouldContain("field 42");
        Should.Throw<MessageFormatException>(() => Message.Read(bytes, Lab)).Position.ShouldBe(20);
    }

    [Fact]
    public void A_character_that_is_not_hex_in_the_bitmap()
    {
        var bytes = Samples.Bytes(Samples.Request.Replace("7238000000C08000", "72380000G0C08000", StringComparison.Ordinal));

        Should.Throw<ParseException>(() => Theirs.Read(bytes)).Message.ShouldBe("ISO8583 MessageFactory cannot parse fields");
        Should.Throw<MessageFormatException>(() => Message.Read(bytes, Lab)).Position.ShouldBe(12);
    }

    [Fact]
    public void A_message_type_with_no_parse_map()
    {
        var bytes = Samples.Bytes("0200" + "2000000000000000" + "000000");

        // Not a ParseException: a caller that catches only parse errors misses it.
        Should.Throw<KeyNotFoundException>(() => Theirs.Read(bytes));
        Message.Read(bytes, Lab).Fields[3].ShouldBe("000000");
    }

    [Fact]
    public void Spaces_that_fill_a_field()
    {
        var bytes = Samples.Bytes(Samples.Request);

        Theirs.Read(bytes).GetField(42).ToString().ShouldBe("MARKET 42      ");
        Message.Read(bytes, Lab).Fields[42].ShouldBe("MARKET 42");
    }

    [Fact]
    public void A_value_too_long_for_its_field()
    {
        var theirs = Theirs.Factory().NewMessage(0x0100);
        theirs.SetValue(41, "TERMINAL-01", IsoType.ALPHA, 8);
        var ours = new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [41] = "TERMINAL-01" });

        // They cut it to 8 characters without a word.
        Samples.Bytes("0100" + "0000000000800000" + "TERMINAL").ShouldBe(Theirs.Bytes(theirs));
        Should.Throw<ArgumentException>(() => ours.ToBytes(Lab)).Message.ShouldStartWith("The field holds 8 characters, not 11.");
    }

    [Fact]
    public void Letters_written_into_a_numeric_field()
    {
        var theirs = Theirs.Factory().NewMessage(0x0100);
        theirs.SetValue(3, "12AB56", IsoType.NUMERIC, 6);
        var ours = new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [3] = "12AB56" });

        Samples.Bytes("0100" + "2000000000000000" + "12AB56").ShouldBe(Theirs.Bytes(theirs));
        Should.Throw<ArgumentException>(() => ours.ToBytes(Lab));
    }

    [Fact]
    public void The_PAN_in_the_debug_text()
    {
        var bytes = Samples.Bytes(Samples.Request);

        Theirs.Read(bytes).DebugString().ShouldContain("4111111111111111");
        Message.Read(bytes, Lab).ToString().ShouldNotContain("4111111111111111");
    }

    [Fact]
    public void Every_broken_request_we_accept_they_accept_too()
    {
        var original = Samples.Bytes(Samples.Request);
        var theirs = Theirs.Factory();
        var weAccept = 0;
        var theyAccept = 0;

        foreach (var input in Broken(original))
        {
            var ours = Accepts(() => Message.Read(input, Lab));
            var their = Accepts(() => theirs.ParseMessage(input.ToInt8(), 0));
            weAccept += ours ? 1 : 0;
            theyAccept += their ? 1 : 0;

            if (ours)
            {
                their.ShouldBeTrue(Convert.ToHexString(input));
            }
        }

        // The single changed bytes we still accept land in text fields, where they are allowed.
        theyAccept.ShouldBeGreaterThan(3 * weAccept);
    }

    [Fact]
    public void They_also_write_numbers_in_BCD()
    {
        var factory = new NetCore8583.Builder.MessageFactoryBuilder<IsoMessage>()
            .WithBinaryMessages()
            .WithBinaryBitmap()
            .Build();
        var echo = factory.NewMessage(0x0800);
        echo.SetValue(7, "1218143005", IsoType.NUMERIC, 10);
        echo.SetValue(11, "000001", IsoType.NUMERIC, 6);
        echo.SetValue(70, "301", IsoType.NUMERIC, 3);

        // 55 bytes in ASCII, 28 here: two digits in a byte, and a bitmap of 8 bytes a half.
        Convert.ToHexString(Theirs.Bytes(echo)).ShouldBe(
            "0800" + // MTI, 2 bytes
            "8220000000000000" + "0400000000000000" + // both bitmaps, binary
            "1218143005" + // 7, 5 bytes
            "000001" + // 11, 3 bytes
            "0301"); // 70: 3 digits, padded to 4
    }

    // Every request cut short, and every request with one byte after the MTI changed.
    private static IEnumerable<byte[]> Broken(byte[] original)
    {
        byte[] replacements = [0x00, (byte)' ', (byte)'0', (byte)'9', (byte)'Z', (byte)'z', 0x7F, 0xC4, 0xFF];
        for (var length = 0; length < original.Length; length++)
        {
            yield return original[..length];
        }

        for (var position = 4; position < original.Length; position++)
        {
            foreach (var replacement in replacements.Where(r => r != original[position]))
            {
                var input = (byte[])original.Clone();
                input[position] = replacement;
                yield return input;
            }
        }
    }

    private static bool Accepts(Func<object?> read)
    {
        try
        {
            return read() is not null;
        }
        catch (Exception exception) when (exception is FormatException or KeyNotFoundException)
        {
            return false;
        }
    }
}
