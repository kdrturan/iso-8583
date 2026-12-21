using System.Text;
using Iso8583;

namespace Iso8583.Tests;

/// <summary>A whole message, taken apart by hand first: the issuer approves 30.00 TRY.</summary>
public sealed class HandDecodedMessageTests
{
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

    // What the two sides agreed on. The message itself says nothing about lengths.
    private static readonly Dictionary<int, FixedField> Specification = new()
    {
        [3] = new(FieldContent.Numeric, 6),
        [4] = new(FieldContent.Numeric, 12),
        [7] = new(FieldContent.Numeric, 10),
        [11] = new(FieldContent.Numeric, 6),
        [37] = new(FieldContent.Alphanumeric, 12),
        [38] = new(FieldContent.Alphanumeric, 6),
        [39] = new(FieldContent.Alphanumeric, 2),
        [41] = new(FieldContent.AlphanumericSpecial, 8),
        [49] = new(FieldContent.Numeric, 3),
    };

    private static readonly Dictionary<int, string> Values = new()
    {
        [3] = "000000",
        [4] = "000000003000",
        [7] = "1218143005",
        [11] = "000123",
        [37] = "635214000123",
        [38] = "A1B2C3",
        [39] = "00",
        [41] = "TERM0001",
        [49] = "949",
    };

    [Fact]
    public void The_approval_is_read_field_by_field()
    {
        var message = Encoding.ASCII.GetBytes(Approval);

        MessageTypeIndicator.Read(message).ShouldBe(MessageTypeIndicator.AuthorizationResponse);
        var offset = MessageTypeIndicator.Length;
        var bitmap = Bitmap.Read(message, offset);
        offset += Bitmap.Length;

        var read = new Dictionary<int, string>();
        foreach (var field in bitmap.Fields)
        {
            read[field] = Specification[field].Read(message, offset);
            offset += Specification[field].Length;
        }

        read.ShouldBe(Values);
        offset.ShouldBe(message.Length);
    }

    [Fact]
    public void The_same_values_write_the_same_bytes()
    {
        var bitmap = Bitmap.Of([.. Values.Keys]);
        var buffer = new byte[100];

        var offset = MessageTypeIndicator.AuthorizationResponse.WriteTo(buffer);
        offset += bitmap.WriteTo(buffer.AsSpan(offset));
        foreach (var field in bitmap.Fields)
        {
            offset += Specification[field].Write(Values[field], buffer.AsSpan(offset));
        }

        Encoding.ASCII.GetString(buffer, 0, offset).ShouldBe(Approval);
    }
}
