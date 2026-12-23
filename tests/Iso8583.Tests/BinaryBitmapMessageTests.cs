using System.Text;
using Iso8583;

namespace Iso8583.Tests;

/// <summary>
/// The hand-decoded messages again, with the bitmap as bytes. Only the bitmap changes: the type and every field are
/// written as before, and the codec reads them through another specification.
/// </summary>
public sealed class BinaryBitmapMessageTests
{
    private const string AsciiEcho = "0800" + "8220000000000000" + "0400000000000000" + "1218143005" + "000001" + "301";

    private const string AsciiRequest =
        "0100" + "7238000000C08000" + "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" +
        "173005" + "1218" + "TERM0001" + "MARKET 42      " + "949";

    private static readonly Specification Ascii = Specification.Lab1987;
    private static readonly Specification Binary = Specification.Lab1987.WithBitmapEncoding(BitmapEncoding.Binary);

    // "Are you there?": 39 bytes instead of 55.
    private static readonly byte[] Echo =
    [
        .. "0800"u8,
        0x82, 0x20, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // fields 1 (a secondary bitmap follows), 7, 11
        0x04, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, // field 70
        .. "1218143005"u8, // 7
        .. "000001"u8, // 11
        .. "301"u8, // 70: echo test
    ];

    // The authorization request: 100 bytes instead of 108.
    private static readonly byte[] Request =
    [
        .. "0100"u8,
        0x72, 0x38, 0x00, 0x00, 0x00, 0xC0, 0x80, 0x00, // fields 2, 3, 4, 7, 11, 12, 13, 41, 42, 49
        .. "16"u8, .. "4111111111111111"u8, // 2: PAN, 16 digits
        .. "000000"u8, // 3: purchase
        .. "000000003000"u8, // 4: 30.00
        .. "1218143005"u8, // 7
        .. "000123"u8, // 11
        .. "173005"u8, // 12
        .. "1218"u8, // 13
        .. "TERM0001"u8, // 41
        .. "MARKET 42      "u8, // 42
        .. "949"u8, // 49: TRY
    ];

    [Fact]
    public void A_binary_echo_carries_what_the_ascii_echo_carries()
    {
        var binary = Message.Read(Echo, Binary);
        var ascii = Message.Read(Encoding.ASCII.GetBytes(AsciiEcho), Ascii);

        binary.Type.ShouldBe(ascii.Type);
        binary.Fields.ShouldBe(ascii.Fields, ignoreOrder: true);
    }

    [Fact]
    public void A_binary_request_carries_what_the_ascii_request_carries()
    {
        var binary = Message.Read(Request, Binary);

        binary.Fields.ShouldBe(Message.Read(Encoding.ASCII.GetBytes(AsciiRequest), Ascii).Fields, ignoreOrder: true);
        binary.ToString().ShouldStartWith("0100 2=411111******1111 3=000000");
    }

    [Fact]
    public void What_is_read_is_written_back_byte_for_byte()
    {
        Message.Read(Echo, Binary).ToBytes(Binary).ShouldBe(Echo);
        Message.Read(Request, Binary).ToBytes(Binary).ShouldBe(Request);
    }

    // 8 bytes shorter for each bitmap; after the bitmaps, the bytes are the same.
    [Theory]
    [InlineData(AsciiRequest, 20, 12)]
    [InlineData(AsciiEcho, 36, 20)]
    public void Only_the_bitmap_differs(string asciiText, int asciiFieldsStart, int binaryFieldsStart)
    {
        var message = Message.Read(Encoding.ASCII.GetBytes(asciiText), Ascii);

        var ascii = message.ToBytes(Ascii);
        var binary = message.ToBytes(Binary);

        (ascii.Length - binary.Length).ShouldBe(asciiFieldsStart - binaryFieldsStart);
        binary[..4].ShouldBe(ascii[..4]);
        binary[binaryFieldsStart..].ShouldBe(ascii[asciiFieldsStart..]);
    }

    // 0x72 is the letter r: not a hex digit.
    [Fact]
    public void A_binary_bitmap_read_as_ascii_is_refused_at_its_first_byte() =>
        Should.Throw<MessageFormatException>(() => Message.Read(Request, Ascii)).Position.ShouldBe(4);

    // The digit 7 is the byte 0x37, 0011 0111 as bits: the fields 3, 4, 6, 7 and 8. Nothing defines field 6.
    [Fact]
    public void An_ascii_bitmap_read_as_binary_names_fields_that_are_not_there()
    {
        var error = Should.Throw<MessageFormatException>(() =>
            Message.Read(Encoding.ASCII.GetBytes(AsciiRequest), Binary));

        error.Message.ShouldContain("Field 6");
        error.Position.ShouldBe(4);
    }
}
