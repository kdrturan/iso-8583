namespace Iso8583;

/// <summary>
/// How one field is written: what it may hold, and how its length is known. The message itself says neither; the
/// <see cref="Specification"/> both sides agreed on does.
/// </summary>
/// <remarks>
/// A value that cannot be written is the caller's mistake, an <see cref="ArgumentException"/>; bytes that cannot be
/// read are the peer's, a <see cref="MessageFormatException"/>.
/// </remarks>
public abstract record FieldDefinition
{
    private protected FieldDefinition(FieldContent content)
    {
        if (!Enum.IsDefined(content))
        {
            throw new ArgumentOutOfRangeException(nameof(content), content, "Not a content this codec knows.");
        }

        Content = content;
    }

    public FieldContent Content { get; }

    /// <summary>
    /// Reads the field that starts at <paramref name="offset"/>, and moves <paramref name="offset"/> past it: the
    /// length of a variable field is known only once it has been read.
    /// </summary>
    /// <exception cref="MessageFormatException">The message ends too early, or a byte does not belong in the field.</exception>
    public abstract string Read(ReadOnlySpan<byte> message, ref int offset);

    /// <summary>Writes the value as the field carries it.</summary>
    /// <returns>The number of bytes written.</returns>
    /// <exception cref="ArgumentException">
    /// The value does not fit the field, or the destination is too short. A value is never cut: half an amount is
    /// another amount.
    /// </exception>
    public abstract int Write(string value, Span<byte> destination);

    /// <summary>Checks a value before it is written.</summary>
    private protected void CheckValue(string value, int maxLength)
    {
        ArgumentNullException.ThrowIfNull(value);

        if (value.Length > maxLength)
        {
            throw new ArgumentException($"The field holds {maxLength} characters, not {value.Length}.", nameof(value));
        }

        foreach (var c in value)
        {
            if (!Allows(c))
            {
                throw new ArgumentException($"U+{(int)c:X4} does not belong in a field of {Content}.", nameof(value));
            }
        }
    }

    /// <summary>Checks the bytes of a value that was read; <paramref name="offset"/> is where they start.</summary>
    private protected void CheckBytes(ReadOnlySpan<byte> value, int offset)
    {
        for (var i = 0; i < value.Length; i++)
        {
            if (!Allows((char)value[i]))
            {
                throw new MessageFormatException($"0x{value[i]:X2} does not belong in a field of {Content}.", offset + i);
            }
        }
    }

    private bool Allows(char c) => Content switch
    {
        FieldContent.Numeric => char.IsAsciiDigit(c),
        FieldContent.Alphanumeric => char.IsAsciiLetterOrDigit(c),
        FieldContent.AlphanumericSpecial => c is >= ' ' and <= '~',
        _ => throw new InvalidOperationException($"{Content} is not a content this codec knows."),
    };
}
