using System.Text;
using Iso8583;

namespace Iso8583.Tests;

public sealed class MessageTypeIndicatorTests
{
    [Theory]
    [InlineData("0100", 0, 1, 0, 0)]
    [InlineData("0110", 0, 1, 1, 0)]
    [InlineData("0420", 0, 4, 2, 0)]
    [InlineData("0801", 0, 8, 0, 1)]
    public void Each_digit_has_its_meaning(string text, int version, int @class, int function, int origin)
    {
        var mti = MessageTypeIndicator.Parse(text);

        mti.Version.ShouldBe(version);
        mti.Class.ShouldBe(@class);
        mti.Function.ShouldBe(function);
        mti.Origin.ShouldBe(origin);
        mti.ToString().ShouldBe(text);
    }

    [Theory]
    [InlineData("0100", "0110")]
    [InlineData("0200", "0210")]
    [InlineData("0400", "0410")]
    [InlineData("0420", "0430")]
    [InlineData("0800", "0810")]
    public void A_request_or_an_advice_names_its_response(string request, string response) =>
        MessageTypeIndicator.Parse(request).Response().ShouldBe(MessageTypeIndicator.Parse(response));

    [Theory]
    [InlineData("0110")]
    [InlineData("0430")]
    public void A_response_expects_no_response(string text)
    {
        var mti = MessageTypeIndicator.Parse(text);

        mti.ExpectsResponse.ShouldBeFalse();
        Should.Throw<InvalidOperationException>(() => mti.Response());
    }

    [Fact]
    public void The_named_indicators_are_the_ones_the_lab_uses()
    {
        MessageTypeIndicator.AuthorizationRequest.ToString().ShouldBe("0100");
        MessageTypeIndicator.AuthorizationResponse.ToString().ShouldBe("0110");
        MessageTypeIndicator.ReversalRequest.ToString().ShouldBe("0400");
        MessageTypeIndicator.NetworkManagementRequest.ToString().ShouldBe("0800");
        MessageTypeIndicator.NetworkManagementResponse.ToString().ShouldBe("0810");
    }

    [Fact]
    public void It_is_read_from_the_first_four_bytes_and_leaves_the_rest()
    {
        var message = Encoding.ASCII.GetBytes("08008220000000000000");

        MessageTypeIndicator.Read(message).ShouldBe(MessageTypeIndicator.NetworkManagementRequest);
    }

    [Fact]
    public void It_is_written_as_four_ascii_digits()
    {
        var buffer = new byte[6];

        var written = MessageTypeIndicator.AuthorizationRequest.WriteTo(buffer);

        written.ShouldBe(4);
        buffer.ShouldBe([(byte)'0', (byte)'1', (byte)'0', (byte)'0', 0, 0]);
    }

    [Fact]
    public void What_is_written_reads_back_the_same()
    {
        var buffer = new byte[MessageTypeIndicator.Length];
        var mti = MessageTypeIndicator.Parse("0430");

        mti.WriteTo(buffer);

        MessageTypeIndicator.Read(buffer).ShouldBe(mti);
    }

    [Fact]
    public void Writing_needs_four_bytes() =>
        Should.Throw<ArgumentException>(() => MessageTypeIndicator.AuthorizationRequest.WriteTo(new byte[3]));

    [Theory]
    [InlineData("100")]
    [InlineData("01000")]
    [InlineData("")]
    public void Anything_but_four_digits_is_refused(string text) =>
        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Parse(text));

    [Theory]
    [InlineData("01A0", 2)]
    [InlineData("01 0", 2)]
    [InlineData("010٠", 3)] // an Arabic-Indic zero: a digit to char.IsDigit, not to ISO 8583
    [InlineData("010İ", 3)] // U+0130: cut to a byte it would be 0x30, the digit 0
    public void A_byte_that_is_not_an_ascii_digit_is_named_by_its_position(string text, int position) =>
        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Parse(text)).Position.ShouldBe(position);

    [Fact]
    public void Ebcdic_digits_are_not_ascii_digits()
    {
        // "0100" in EBCDIC, as some hosts still send it.
        byte[] ebcdic = [0xF0, 0xF1, 0xF0, 0xF0];

        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Read(ebcdic)).Position.ShouldBe(0);
    }

    [Fact]
    public void Too_few_bytes_are_refused() =>
        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Read("010"u8)).Position.ShouldBe(3);

    [Theory]
    [InlineData("1100")] // 1993
    [InlineData("2100")] // 2003
    public void Only_the_1987_version_is_read(string text) =>
        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Parse(text)).Position.ShouldBe(0);

    [Theory]
    [InlineData("0000")]
    [InlineData("0900")]
    public void Reserved_classes_are_refused(string text) =>
        Should.Throw<MessageFormatException>(() => MessageTypeIndicator.Parse(text)).Position.ShouldBe(1);

    [Fact]
    public void Two_indicators_with_the_same_digits_are_equal() =>
        MessageTypeIndicator.Parse("0100").ShouldBe(MessageTypeIndicator.AuthorizationRequest);
}
