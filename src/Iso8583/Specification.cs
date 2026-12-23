namespace Iso8583;

/// <summary>
/// What two sides agreed on: for each field number, how the field is written, and how the bitmap is written. ISO 8583
/// is a frame, not one format; another network is another specification, and the codec does not change.
/// </summary>
public sealed class Specification
{
    private readonly Dictionary<int, FieldDefinition> _fields;

    /// <exception cref="ArgumentOutOfRangeException">
    /// A field number is not a data field (2 to 128, except 65), or the encoding is not one of <see cref="BitmapEncoding"/>.
    /// </exception>
    public Specification(
        IReadOnlyDictionary<int, FieldDefinition> fields, BitmapEncoding bitmapEncoding = BitmapEncoding.Ascii)
    {
        ArgumentNullException.ThrowIfNull(fields);
        if (!Enum.IsDefined(bitmapEncoding))
        {
            throw new ArgumentOutOfRangeException(nameof(bitmapEncoding), bitmapEncoding, "Not a bitmap encoding.");
        }

        foreach (var (number, definition) in fields)
        {
            if (!Bitmap.IsDataField(number))
            {
                throw new ArgumentOutOfRangeException(nameof(fields), number, "A data field is between 2 and 128, and is not 65.");
            }

            ArgumentNullException.ThrowIfNull(definition, nameof(fields));
        }

        _fields = new Dictionary<int, FieldDefinition>(fields);
        BitmapEncoding = bitmapEncoding;
    }

    /// <summary>The fields of ISO 8583:1987 that the lab uses, as the standard defines them, with an ASCII bitmap.</summary>
    public static Specification Lab1987 { get; } = new(new Dictionary<int, FieldDefinition>
    {
        [2] = new VariableField(FieldContent.Numeric, 2, 19), // PAN
        [3] = new FixedField(FieldContent.Numeric, 6), // processing code
        [4] = new FixedField(FieldContent.Numeric, 12), // amount, in minor units
        [7] = new FixedField(FieldContent.Numeric, 10), // transmission date and time, MMDDhhmmss
        [11] = new FixedField(FieldContent.Numeric, 6), // STAN
        [12] = new FixedField(FieldContent.Numeric, 6), // local time, hhmmss
        [13] = new FixedField(FieldContent.Numeric, 4), // local date, MMDD
        [37] = new FixedField(FieldContent.Alphanumeric, 12), // RRN
        [38] = new FixedField(FieldContent.Alphanumeric, 6), // approval code
        [39] = new FixedField(FieldContent.Alphanumeric, 2), // response code
        [41] = new FixedField(FieldContent.AlphanumericSpecial, 8), // terminal
        [42] = new FixedField(FieldContent.AlphanumericSpecial, 15), // merchant
        [49] = new FixedField(FieldContent.Numeric, 3), // currency, ISO 4217
        [70] = new FixedField(FieldContent.Numeric, 3), // network management code
    });

    /// <summary>How the bitmap is written.</summary>
    public BitmapEncoding BitmapEncoding { get; }

    /// <summary>How the field is written.</summary>
    /// <exception cref="KeyNotFoundException">The specification does not define the field.</exception>
    public FieldDefinition this[int field] =>
        _fields.TryGetValue(field, out var definition)
            ? definition
            : throw new KeyNotFoundException($"Field {field} is not in the specification.");

    public bool Defines(int field) => _fields.ContainsKey(field);

    /// <summary>The same fields, with the bitmap written in another way. This specification does not change.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The encoding is not one of <see cref="BitmapEncoding"/>.</exception>
    public Specification WithBitmapEncoding(BitmapEncoding encoding) => new(_fields, encoding);
}
