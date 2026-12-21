namespace Iso8583;

/// <summary>
/// A field that always takes the same number of bytes: <c>n12</c>, <c>an2</c>, <c>ans15</c>. The message does not
/// carry the length; both sides know it from the specification.
/// </summary>
/// <remarks>
/// A value that cannot be written is the caller's mistake, an <see cref="ArgumentException"/>; bytes that cannot be
/// read are the peer's, a <see cref="MessageFormatException"/>.
/// </remarks>
public sealed record FixedField
{
    public FixedField(FieldContent content, int length)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(length);

        Content = content;
        Length = length;
    }

    public FieldContent Content { get; }

    public int Length { get; }

    /// <summary>
    /// Reads the field that starts at <paramref name="offset"/>. The zeros that fill a number are kept, since the
    /// field may be a code such as <c>000000</c>; the spaces that fill a text are not.
    /// </summary>
    /// <exception cref="MessageFormatException">The message ends too early, or a byte does not belong in the field.</exception>
    public string Read(ReadOnlySpan<byte> message, int offset)
    {
        var source = message[offset..];
        if (source.Length < Length)
        {
            throw new MessageFormatException(
                $"The field needs {Length} bytes, and only {source.Length} came.", message.Length);
        }

        source = source[..Length];
        if (Content != FieldContent.Numeric)
        {
            source = source.TrimEnd((byte)' ');
        }

        for (var i = 0; i < source.Length; i++)
        {
            if (!Allows((char)source[i]))
            {
                throw new MessageFormatException($"0x{source[i]:X2} does not belong in a field of {Content}.", offset + i);
            }
        }

        return System.Text.Encoding.ASCII.GetString(source);
    }

    /// <summary>Writes the value, filled to the length of the field.</summary>
    /// <returns>The number of bytes written, always <see cref="Length"/>.</returns>
    /// <exception cref="ArgumentException">
    /// The value is too long, has a character that does not belong in the field, or is a number with no digits; or
    /// the destination is too short. A value is never cut: half an amount is another amount.
    /// </exception>
    public int Write(string value, Span<byte> destination)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > Length)
        {
            throw new ArgumentException($"The field holds {Length} characters, not {value.Length}.", nameof(value));
        }

        if (value.Length == 0 && Content == FieldContent.Numeric)
        {
            throw new ArgumentException("A number needs at least one digit.", nameof(value));
        }

        foreach (var c in value)
        {
            if (!Allows(c))
            {
                throw new ArgumentException($"U+{(int)c:X4} does not belong in a field of {Content}.", nameof(value));
            }
        }

        if (destination.Length < Length)
        {
            throw new ArgumentException($"Writing the field needs {Length} bytes.", nameof(destination));
        }

        var filled = Content == FieldContent.Numeric ? value.PadLeft(Length, '0') : value.PadRight(Length, ' ');

        return System.Text.Encoding.ASCII.GetBytes(filled, destination);
    }

    private bool Allows(char c) => Content switch
    {
        FieldContent.Numeric => char.IsAsciiDigit(c),
        FieldContent.Alphanumeric => char.IsAsciiLetterOrDigit(c),
        FieldContent.AlphanumericSpecial => c is >= ' ' and <= '~',
        _ => throw new InvalidOperationException($"{Content} is not a content this codec knows."),
    };
}
