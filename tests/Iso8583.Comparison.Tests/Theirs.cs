using System.Text;
using NetCore8583;
using NetCore8583.Builder;
using NetCore8583.Extensions;

namespace Iso8583.Comparison.Tests;

/// <summary>The lab's specification, set up a second time in NetCore8583.</summary>
internal static class Theirs
{
    // The same fields as Specification.Lab1987. A length of 0 means the field says its own length.
    private static readonly Dictionary<int, (IsoType Type, int Length)> Fields = new()
    {
        [2] = (IsoType.LLVAR, 19),
        [3] = (IsoType.NUMERIC, 6),
        [4] = (IsoType.NUMERIC, 12),
        [7] = (IsoType.NUMERIC, 10),
        [11] = (IsoType.NUMERIC, 6),
        [12] = (IsoType.NUMERIC, 6),
        [13] = (IsoType.NUMERIC, 4),
        [37] = (IsoType.ALPHA, 12),
        [38] = (IsoType.ALPHA, 6),
        [39] = (IsoType.ALPHA, 2),
        [41] = (IsoType.ALPHA, 8),
        [42] = (IsoType.ALPHA, 15),
        [49] = (IsoType.NUMERIC, 3),
        [70] = (IsoType.NUMERIC, 3),
    };

    // NetCore8583 needs a parse map for every message type it reads. Ours has one table for all of them.
    private static readonly int[] Types = [0x0100, 0x0110, 0x0400, 0x0410, 0x0800, 0x0810];

    /// <summary>A factory that reads and writes the lab's messages.</summary>
    public static MessageFactory<IsoMessage> Factory(BitmapEncoding bitmapEncoding = BitmapEncoding.Ascii)
    {
        var builder = new MessageFactoryBuilder<IsoMessage>()
            .WithEncoding(Encoding.ASCII)
            .WithBinaryBitmap(bitmapEncoding == BitmapEncoding.Binary);
        foreach (var type in Types)
        {
            builder.WithParseMap(type, map =>
            {
                foreach (var (field, (isoType, length)) in Fields)
                {
                    map.Field(field, isoType, length);
                }
            });
        }

        return builder.Build();
    }

    /// <summary>Reads bytes. NetCore8583 works on signed bytes, as Java does.</summary>
    public static IsoMessage Read(byte[] bytes, BitmapEncoding bitmapEncoding = BitmapEncoding.Ascii) =>
        Factory(bitmapEncoding).ParseMessage(bytes.ToInt8(), 0);

    /// <summary>Builds a NetCore8583 message with the fields of one of ours.</summary>
    public static IsoMessage From(Message ours, BitmapEncoding bitmapEncoding = BitmapEncoding.Ascii)
    {
        // The type is written as hex, 0x0100, so that its digits read as the MTI.
        var message = Factory(bitmapEncoding).NewMessage(Convert.ToInt32(ours.Type.ToString(), 16));
        foreach (var (field, value) in ours.Fields)
        {
            var (type, length) = Fields[field];
            message.SetValue(field, value, type, length);
        }

        return message;
    }

    /// <summary>The message's bytes, unsigned again.</summary>
    public static byte[] Bytes(IsoMessage message) => message.WriteData().ToUint8();
}
