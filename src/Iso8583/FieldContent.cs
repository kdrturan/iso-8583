namespace Iso8583;

/// <summary>What a field may hold, and so how it is padded to its length.</summary>
public enum FieldContent
{
    /// <summary><c>n</c>: digits, filled with zeros on the left.</summary>
    Numeric,

    /// <summary><c>an</c>: letters and digits, filled with spaces on the right.</summary>
    Alphanumeric,

    /// <summary><c>ans</c>: printable ASCII, filled with spaces on the right.</summary>
    AlphanumericSpecial,
}
