using System.Text;
using Iso8583;

namespace Iso8583.Tests;

/// <summary>Whole messages, taken apart by hand first, read and written with the lab's specification.</summary>
public sealed class HandDecodedMessageTests
{
    // The issuer approves 30.00 TRY. Only fixed fields, only the primary bitmap.
    private const string Approval =
        "0110" + // response to an authorization request
        "322000000E808000" + // fields 3, 4, 7, 11, 37, 38, 39, 41, 49
        "000000" + // 3: purchase
        "000000003000" + // 4: 30.00
        "1218143005" + // 7: 18 December, 14:30:05
        "000123" + // 11: STAN
        "635214000123" + // 37: RRN
        "A1B2C3" + // 38: approval code
        "00" + // 39: approved
        "TERM0001" + // 41: terminal
        "949"; // 49: TRY

    // The acquirer asks for it. The PAN is a variable field: its length comes first.
    private const string Request =
        "0100" + // authorization request
        "7238000000C08000" + // fields 2, 3, 4, 7, 11, 12, 13, 41, 42, 49
        "16" + "4111111111111111" + // 2: PAN, 16 digits
        "000000" + // 3: purchase
        "000000003000" + // 4: 30.00
        "1218143005" + // 7: transmission, in UTC
        "000123" + // 11: STAN
        "173005" + // 12: local time, 17:30:05
        "1218" + // 13: local date
        "TERM0001" + // 41: terminal
        "MARKET 42      " + // 42: merchant, filled with spaces
        "949"; // 49: TRY

    // "Are you there?" Field 70 is above 64, so a secondary bitmap follows.
    private const string Echo =
        "0800" + // network management request
        "8220000000000000" + // fields 1 (a secondary bitmap follows), 7, 11
        "0400000000000000" + // field 70
        "1218143005" + // 7
        "000001" + // 11
        "301"; // 70: echo test

    public static TheoryData<string, string, Dictionary<int, string>> Messages => new()
    {
        {
            Approval, "0110", new()
            {
                [3] = "000000", [4] = "000000003000", [7] = "1218143005", [11] = "000123", [37] = "635214000123",
                [38] = "A1B2C3", [39] = "00", [41] = "TERM0001", [49] = "949",
            }
        },
        {
            Request, "0100", new()
            {
                [2] = "4111111111111111", [3] = "000000", [4] = "000000003000", [7] = "1218143005", [11] = "000123",
                [12] = "173005", [13] = "1218", [41] = "TERM0001", [42] = "MARKET 42", [49] = "949",
            }
        },
        {
            Echo, "0800", new() { [7] = "1218143005", [11] = "000001", [70] = "301" }
        },
    };

    [Theory]
    [MemberData(nameof(Messages))]
    public void The_message_is_read_field_by_field(string text, string mti, Dictionary<int, string> values)
    {
        var message = Encoding.ASCII.GetBytes(text);

        MessageTypeIndicator.Read(message).ShouldBe(MessageTypeIndicator.Parse(mti));
        var offset = MessageTypeIndicator.Length;
        var bitmap = Bitmap.Read(message, offset, BitmapEncoding.Ascii);
        offset += bitmap.LengthIn(BitmapEncoding.Ascii);

        var read = new Dictionary<int, string>();
        foreach (var field in bitmap.Fields)
        {
            read[field] = Specification.Lab1987[field].Read(message, ref offset);
        }

        read.ShouldBe(values);
        offset.ShouldBe(message.Length);
    }

    [Theory]
    [MemberData(nameof(Messages))]
    public void The_same_values_write_the_same_bytes(string text, string mti, Dictionary<int, string> values)
    {
        var bitmap = Bitmap.Of([.. values.Keys]);
        var buffer = new byte[200];

        var offset = MessageTypeIndicator.Parse(mti).WriteTo(buffer);
        offset += bitmap.WriteTo(buffer.AsSpan(offset), BitmapEncoding.Ascii);
        foreach (var field in bitmap.Fields)
        {
            offset += Specification.Lab1987[field].Write(values[field], buffer.AsSpan(offset));
        }

        Encoding.ASCII.GetString(buffer, 0, offset).ShouldBe(text);
    }
}
