using System.Text;
using Iso8583;

namespace Iso8583.Tests;

public sealed class MessageTests
{
    private const string Request =
        "0100" + "7238000000C08000" + "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" +
        "173005" + "1218" + "TERM0001" + "MARKET 42      " + "949";

    private const string Echo = "0800" + "8220000000000000" + "0400000000000000" + "1218143005" + "000001" + "301";

    private static readonly Specification Lab = Specification.Lab1987;

    [Fact]
    public void A_message_is_read_whole()
    {
        var message = Message.Read(Ascii(Request), Lab);

        message.Type.ShouldBe(MessageTypeIndicator.AuthorizationRequest);
        message.Fields.Keys.Order().ShouldBe([2, 3, 4, 7, 11, 12, 13, 41, 42, 49]);
        message[2].ShouldBe("4111111111111111");
        message[4].ShouldBe("000000003000");
        message[42].ShouldBe("MARKET 42");
    }

    [Theory]
    [InlineData(Request)]
    [InlineData(Echo)]
    public void What_is_read_writes_the_same_bytes(string text) =>
        Encoding.ASCII.GetString(Message.Read(Ascii(text), Lab).ToBytes(Lab)).ShouldBe(text);

    [Fact]
    public void What_is_written_reads_back_the_same()
    {
        var echo = new Message(MessageTypeIndicator.NetworkManagementRequest, new Dictionary<int, string>
        {
            [70] = "301",
            [11] = "000001",
            [7] = "1218143005",
        });

        var read = Message.Read(echo.ToBytes(Lab), Lab);

        read.Type.ShouldBe(echo.Type);
        read.Fields.ShouldBe(echo.Fields, ignoreOrder: true);
        Encoding.ASCII.GetString(echo.ToBytes(Lab)).ShouldBe(Echo);
    }

    [Fact]
    public void The_bitmap_follows_from_the_fields() =>
        Message.Read(Ascii(Echo), Lab).Bitmap.ShouldBe(Bitmap.Of(7, 11, 70));

    [Fact]
    public void Writing_into_a_buffer_says_how_much_was_written()
    {
        var buffer = new byte[200];

        var written = Message.Read(Ascii(Request), Lab).WriteTo(buffer, Lab);

        written.ShouldBe(Request.Length);
        Encoding.ASCII.GetString(buffer, 0, written).ShouldBe(Request);
    }

    [Fact]
    public void A_field_the_message_does_not_carry_is_asked_for_by_number() =>
        Should.Throw<KeyNotFoundException>(() => Message.Read(Ascii(Echo), Lab)[39]).Message.ShouldContain("39");

    [Fact]
    public void The_fields_cannot_be_changed_from_outside()
    {
        var fields = new Dictionary<int, string> { [11] = "000001" };
        var message = new Message(MessageTypeIndicator.NetworkManagementRequest, fields);

        fields[11] = "999999";

        message[11].ShouldBe("000001");
        Should.Throw<NotSupportedException>(() => ((IDictionary<int, string>)message.Fields)[11] = "999999");
    }

    [Theory]
    [InlineData(1)]
    [InlineData(65)]
    [InlineData(129)]
    public void Only_data_fields_can_be_carried(int field) =>
        Should.Throw<ArgumentOutOfRangeException>(() =>
            new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [field] = "1" }));

    [Fact]
    public void A_field_the_specification_does_not_define_is_not_written()
    {
        var message = new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [43] = "MARKET" });

        Should.Throw<ArgumentException>(() => message.ToBytes(Lab)).Message.ShouldContain("43");
    }

    [Fact]
    public void A_value_that_does_not_fit_is_not_written()
    {
        var message = new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [4] = "30,00" });

        Should.Throw<ArgumentException>(() => message.ToBytes(Lab));
    }

    [Fact]
    public void The_log_shows_the_card_number_masked()
    {
        var message = Message.Read(Ascii(Request), Lab);

        message.ToString().ShouldBe(
            "0100 2=411111******1111 3=000000 4=000000003000 7=1218143005 11=000123 12=173005 13=1218 " +
            "41=TERM0001 42=MARKET 42 49=949");
        message.ToString().ShouldNotContain("4111111111111111");
    }

    [Theory]
    [InlineData("4111111111111111111", "411111*********1111")]
    [InlineData("4111111111111111", "411111******1111")]
    [InlineData("411111111111111", "***************")] // fewer than six digits would stay hidden
    [InlineData("411111111111", "************")]
    public void Only_six_digits_and_four_are_shown_and_only_of_a_long_enough_number(string pan, string shown) =>
        new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [2] = pan })
            .ToString().ShouldBe($"0100 2={shown}");

    [Theory]
    [InlineData(35)]
    [InlineData(45)]
    [InlineData(52)]
    public void Track_data_and_the_pin_block_are_never_shown(int field) =>
        new Message(MessageTypeIndicator.AuthorizationRequest, new Dictionary<int, string> { [field] = "4111111111111111" })
            .ToString().ShouldBe($"0100 {field}=[hidden]");

    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);
}
