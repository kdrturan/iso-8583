namespace Iso8583;

/// <summary>How a bitmap is written: the two sides agree on it, like on the fields.</summary>
public enum BitmapEncoding
{
    /// <summary>Sixteen ASCII hex digits for each 64 fields: four fields to a byte. Easy to read by eye.</summary>
    Ascii,

    /// <summary>The bits themselves, eight bytes for each 64 fields: eight fields to a byte. Half the length.</summary>
    Binary,
}
