namespace Iso8583;

/// <summary>
/// The four digits that open every ISO 8583 message: version, class, function and origin. <c>0100</c> is an
/// authorization request of the 1987 version, sent by the acquirer; <c>0110</c> is its response.
/// </summary>
/// <remarks>
/// Only the 1987 version (first digit 0) is read: the lab speaks one profile. Classes 0 and 9 are reserved by the
/// standard and refused. <c>default</c> is not a valid indicator; use <see cref="Parse"/> or <see cref="Read"/>.
/// </remarks>
public readonly record struct MessageTypeIndicator
{
    /// <summary>An indicator is always four bytes, one ASCII digit each.</summary>
    public const int Length = 4;

    // The four digits as one number (0100 is 100), so that equality and default need no string.
    private readonly int _value;

    private MessageTypeIndicator(int value) => _value = value;

    public static MessageTypeIndicator AuthorizationRequest { get; } = new(100);

    public static MessageTypeIndicator AuthorizationResponse { get; } = new(110);

    public static MessageTypeIndicator ReversalRequest { get; } = new(400);

    public static MessageTypeIndicator NetworkManagementRequest { get; } = new(800);

    public static MessageTypeIndicator NetworkManagementResponse { get; } = new(810);

    /// <summary>0 for ISO 8583:1987.</summary>
    public int Version => _value / 1000;

    /// <summary>What the message is about: 1 authorization, 2 financial, 4 reversal, 8 network management, ...</summary>
    public int Class => _value / 100 % 10;

    /// <summary>0 request, 1 response to a request, 2 advice, 3 response to an advice, ...</summary>
    public int Function => _value / 10 % 10;

    /// <summary>0 acquirer, 1 acquirer repeat, 2 issuer, ...</summary>
    public int Origin => _value % 10;

    /// <summary>A request or an advice: something that expects a response.</summary>
    public bool ExpectsResponse => Function is 0 or 2;

    /// <summary>The indicator of the response to this message: <c>0100</c> gives <c>0110</c>.</summary>
    /// <exception cref="InvalidOperationException">This message expects no response.</exception>
    public MessageTypeIndicator Response()
    {
        if (!ExpectsResponse)
        {
            throw new InvalidOperationException($"A {this} expects no response.");
        }

        return new MessageTypeIndicator(_value + 10);
    }

    /// <summary>Reads an indicator written as four ASCII digits, such as <c>"0100"</c>.</summary>
    /// <exception cref="MessageFormatException">The text is not a 1987 indicator.</exception>
    public static MessageTypeIndicator Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        if (text.Length != Length)
        {
            throw new MessageFormatException($"A message type indicator has {Length} digits, not {text.Length}.");
        }

        Span<byte> bytes = stackalloc byte[Length];
        for (var i = 0; i < Length; i++)
        {
            // A character above 0x7F would be cut to a byte that might look like a digit.
            bytes[i] = text[i] <= 0x7F ? (byte)text[i] : (byte)0xFF;
        }

        return Read(bytes);
    }

    /// <summary>Reads the indicator from the first four bytes of a message.</summary>
    /// <exception cref="MessageFormatException">There are fewer than four bytes, or they are not a 1987 indicator.</exception>
    public static MessageTypeIndicator Read(ReadOnlySpan<byte> source)
    {
        if (source.Length < Length)
        {
            throw new MessageFormatException(
                $"A message type indicator needs {Length} bytes, and only {source.Length} came.", source.Length);
        }

        var value = 0;
        for (var i = 0; i < Length; i++)
        {
            var b = source[i];
            if (b is < (byte)'0' or > (byte)'9')
            {
                throw new MessageFormatException($"0x{b:X2} is not an ASCII digit.", i);
            }

            value = (value * 10) + (b - '0');
        }

        var indicator = new MessageTypeIndicator(value);
        if (indicator.Version != 0)
        {
            throw new MessageFormatException($"Only ISO 8583:1987 (version 0) is read, not version {indicator.Version}.", 0);
        }

        if (indicator.Class is 0 or 9)
        {
            throw new MessageFormatException($"Message class {indicator.Class} is reserved.", 1);
        }

        return indicator;
    }

    /// <summary>Writes the four ASCII digits.</summary>
    /// <returns>The number of bytes written, always <see cref="Length"/>.</returns>
    /// <exception cref="ArgumentException">The destination is shorter than four bytes.</exception>
    public int WriteTo(Span<byte> destination)
    {
        if (destination.Length < Length)
        {
            throw new ArgumentException($"Writing an indicator needs {Length} bytes.", nameof(destination));
        }

        var value = _value;
        for (var i = Length - 1; i >= 0; i--)
        {
            destination[i] = (byte)('0' + (value % 10));
            value /= 10;
        }

        return Length;
    }

    public override string ToString() => _value.ToString("D4", System.Globalization.CultureInfo.InvariantCulture);
}
