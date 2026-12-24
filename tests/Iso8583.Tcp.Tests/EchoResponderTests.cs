using System.Text;
using Iso8583;
using Iso8583.Tcp;

namespace Iso8583.Tcp.Tests;

public sealed class EchoResponderTests
{
    private const string Echo = "0800" + "8220000000000000" + "0400000000000000" + "1218143005" + "000001" + "301";

    private const string Request =
        "0100" + "7238000000C08000" + "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" +
        "173005" + "1218" + "TERM0001" + "MARKET 42      " + "949";

    private static readonly Specification Lab = Specification.Lab1987;

    [Fact]
    public void An_echo_test_is_approved_with_the_fields_it_came_with()
    {
        var response = Respond(Echo).ShouldNotBeNull();

        response.Type.ShouldBe(MessageTypeIndicator.NetworkManagementResponse);
        response.Fields.ShouldBe(
            new Dictionary<int, string> { [7] = "1218143005", [11] = "000001", [39] = "00", [70] = "301" },
            ignoreOrder: true);
    }

    // 001 is a sign-on: a network management request, but not an echo test.
    [Fact]
    public void Another_network_management_code_is_refused() =>
        Respond(Echo.Replace("000001301", "000001001", StringComparison.Ordinal)).ShouldNotBeNull()[39].ShouldBe("12");

    [Fact]
    public void An_authorization_request_is_refused_as_an_invalid_transaction()
    {
        var response = Respond(Request).ShouldNotBeNull();

        response.Type.ShouldBe(MessageTypeIndicator.AuthorizationResponse);
        response.Fields.ShouldBe(
            new Dictionary<int, string> { [7] = "1218143005", [11] = "000123", [39] = "12" }, ignoreOrder: true);
    }

    [Fact]
    public void A_response_gets_no_response()
    {
        var response = new Message(
            MessageTypeIndicator.NetworkManagementResponse,
            new Dictionary<int, string> { [7] = "1218143005", [11] = "000001", [39] = "00", [70] = "301" });

        EchoResponder.Respond(response.ToBytes(Lab), Lab).ShouldBeNull();
    }

    // The frame said where the message ends: the next one can still be read, so the peer is told what went wrong.
    [Theory]
    [InlineData("0800XYZ", "0810")]
    [InlineData("0100" + "7238000000C08000" + "16" + "41111111", "0110")] // cut inside the card number
    public void Bytes_that_are_not_a_message_get_a_format_error(string text, string type)
    {
        var response = Respond(text).ShouldNotBeNull();

        response.Type.ShouldBe(MessageTypeIndicator.Parse(type));
        response.Fields.ShouldBe(new Dictionary<int, string> { [39] = "30" });
    }

    [Theory]
    [InlineData("0810XYZ")] // a response that cannot be read still expects nothing
    [InlineData("XYZ")] // not even a type to answer
    [InlineData("")]
    public void Bytes_with_no_type_that_expects_a_response_get_nothing(string text) => Respond(text).ShouldBeNull();

    [Fact]
    public void The_log_never_shows_a_card_number_in_the_clear()
    {
        var log = new List<string>();
        var broken = Request.Replace("000000003000", "0000000030O0", StringComparison.Ordinal);

        EchoResponder.Respond(Encoding.ASCII.GetBytes(Request), Lab, log.Add);
        EchoResponder.Respond(Encoding.ASCII.GetBytes(broken), Lab, log.Add);

        log.Count.ShouldBe(2);
        log[0].ShouldContain("2=411111******1111");
        log.ShouldAllBe(line => !line.Contains("4111111111111111"));
        var hexDump = Convert.ToHexString(Encoding.ASCII.GetBytes("4111111111111111"));
        log.ShouldAllBe(line => !line.Contains(hexDump)); // nor as a hex dump
        log[1].ShouldContain("at byte 54");
    }

    private static Message? Respond(string text) => EchoResponder.Respond(Encoding.ASCII.GetBytes(text), Lab);
}
