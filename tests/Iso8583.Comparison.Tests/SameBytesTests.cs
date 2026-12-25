namespace Iso8583.Comparison.Tests;

/// <summary>For the lab's messages, both codecs agree to the byte.</summary>
public sealed class SameBytesTests
{
    private static Specification Spec(BitmapEncoding encoding) => Specification.Lab1987.WithBitmapEncoding(encoding);

    [Theory]
    [MemberData(nameof(Samples.All), MemberType = typeof(Samples))]
    public void Both_write_the_same_bytes(string sample, BitmapEncoding encoding)
    {
        var ours = Message.Read(Samples.Bytes(sample), Specification.Lab1987);

        Theirs.Bytes(Theirs.From(ours, encoding)).ShouldBe(ours.ToBytes(Spec(encoding)));
    }

    [Theory]
    [MemberData(nameof(Samples.All), MemberType = typeof(Samples))]
    public void They_read_what_we_write(string sample, BitmapEncoding encoding)
    {
        var ours = Message.Read(Samples.Bytes(sample), Specification.Lab1987);

        var theirs = Theirs.Read(ours.ToBytes(Spec(encoding)), encoding);

        theirs.Type.ToString("X4", System.Globalization.CultureInfo.InvariantCulture).ShouldBe(ours.Type.ToString());
        foreach (var (field, value) in ours.Fields)
        {
            // TrimEnd: they keep the spaces that fill a field, we take them off. See the differences.
            theirs.GetField(field).ToString().TrimEnd().ShouldBe(value);
        }

        Enumerable.Range(2, 127).Count(theirs.HasField).ShouldBe(ours.Fields.Count);
    }

    [Theory]
    [MemberData(nameof(Samples.All), MemberType = typeof(Samples))]
    public void We_read_what_they_write(string sample, BitmapEncoding encoding)
    {
        var ours = Message.Read(Samples.Bytes(sample), Specification.Lab1987);
        var theirBytes = Theirs.Bytes(Theirs.From(ours, encoding));

        var back = Message.Read(theirBytes, Spec(encoding));

        back.Type.ShouldBe(ours.Type);
        back.Fields.ShouldBe(ours.Fields);
    }
}
