using System.Text;

namespace Iso8583.Comparison.Tests;

/// <summary>The messages taken apart by hand in L.2 to L.4.</summary>
internal static class Samples
{
    public const string Approval =
        "0110" + "322000000E808000" + "000000" + "000000003000" + "1218143005" + "000123" + "635214000123" + "A1B2C3" + "00" +
        "TERM0001" + "949";

    public const string Request =
        "0100" + "7238000000C08000" + "16" + "4111111111111111" + "000000" + "000000003000" + "1218143005" + "000123" +
        "173005" + "1218" + "TERM0001" + "MARKET 42      " + "949";

    public const string Echo = "0800" + "8220000000000000" + "0400000000000000" + "1218143005" + "000001" + "301";

    public const string EchoResponse =
        "0810" + "8220000002000000" + "0400000000000000" + "1218143005" + "000001" + "00" + "301";

    public static byte[] Bytes(string text) => Encoding.ASCII.GetBytes(text);

    public static TheoryData<string, BitmapEncoding> All()
    {
        var data = new TheoryData<string, BitmapEncoding>();
        foreach (var encoding in new[] { BitmapEncoding.Ascii, BitmapEncoding.Binary })
        {
            foreach (var sample in new[] { Approval, Request, Echo, EchoResponse })
            {
                data.Add(sample, encoding);
            }
        }

        return data;
    }
}
