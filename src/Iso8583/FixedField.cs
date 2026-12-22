using System.Text;

namespace Iso8583;

/// <summary>
/// A field that always takes the same number of bytes: <c>n12</c>, <c>an2</c>, <c>ans15</c>. A shorter value is
/// filled: a number with zeros on the left, a text with spaces on the right.
/// </summary>
public sealed record FixedField : FieldDefinition
{
    public FixedField(FieldContent content, int length)
        : base(content)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

        Length = length;
    }

    public int Length { get; }

    /// <inheritdoc/>
    /// <remarks>
    /// The zeros that fill a number are kept, since the field may be a code such as <c>000000</c>; the spaces that
    /// fill a text are not.
    /// </remarks>
    public override string Read(ReadOnlySpan<byte> message, ref int offset)
    {
        var source = message[offset..];
        if (source.Length < Length)
        {
            throw new MessageFormatException(
                $"The field needs {Length} bytes, and only {source.Length} came.", message.Length);
        }

        var value = source[..Length];
        if (Content != FieldContent.Numeric)
        {
            value = value.TrimEnd((byte)' ');
        }

        CheckBytes(value, offset);
        offset += Length;

        return Encoding.ASCII.GetString(value);
    }

    /// <inheritdoc/>
    /// <remarks>A number needs at least one digit: filled with zeros, nothing would become 0.</remarks>
    public override int Write(string value, Span<byte> destination)
    {
        CheckValue(value, Length);

        if (value.Length == 0 && Content == FieldContent.Numeric)
        {
            throw new ArgumentException("A number needs at least one digit.", nameof(value));
        }

        if (destination.Length < Length)
        {
            throw new ArgumentException($"Writing the field needs {Length} bytes.", nameof(destination));
        }

        var filled = Content == FieldContent.Numeric ? value.PadLeft(Length, '0') : value.PadRight(Length, ' ');

        return Encoding.ASCII.GetBytes(filled, destination);
    }
}
