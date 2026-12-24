namespace Iso8583.Tcp;

/// <summary>
/// What the echo server answers to one message. No socket here, only the decision, so that it is tested without a
/// network.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>An echo test (<c>0800</c> with field 70 = <c>301</c>) is approved: <c>0810</c>, field 39 = <c>00</c>.</item>
/// <item>Any other message that expects a response gets one, refused: field 39 = <c>12</c>, invalid transaction.</item>
/// <item>Bytes that are not a message get a format error, field 39 = <c>30</c>, if their type can be read and expects
/// a response. The frame said where the message ends, so the connection goes on.</item>
/// <item>A response or a repeat expects nothing back: nothing is sent.</item>
/// </list>
/// The response carries the fields the peer matches it with: 7, 11 and 70, when the request has them.
/// </remarks>
public static class EchoResponder
{
    public const string Approved = "00";
    public const string InvalidTransaction = "12";
    public const string FormatError = "30";
    public const string EchoTest = "301";

    private static readonly int[] EchoedFields = [7, 11, 70];

    /// <summary>The response to the bytes of one frame, or <c>null</c> when nothing is to be sent back.</summary>
    /// <param name="bytes">One message, as a frame carried it.</param>
    /// <param name="specification">What the server agreed on with the peer on this connection.</param>
    /// <param name="log">
    /// Told what came in. It sees messages as <see cref="Message.ToString"/> shows them, with the card number masked,
    /// and never the bytes of a message that could not be read: they may hold a card number in the clear.
    /// </param>
    public static Message? Respond(ReadOnlySpan<byte> bytes, Specification specification, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(specification);

        Message request;
        try
        {
            request = Message.Read(bytes, specification);
        }
        catch (MessageFormatException error)
        {
            log?.Invoke($"<- {bytes.Length} bytes that are not a message: {error.Message}");
            return FormatErrorResponse(bytes);
        }

        log?.Invoke($"<- {request}");
        if (!request.Type.ExpectsResponse)
        {
            return null;
        }

        var fields = new Dictionary<int, string>();
        foreach (var field in EchoedFields)
        {
            if (request.Fields.TryGetValue(field, out var value))
            {
                fields[field] = value;
            }
        }

        fields[39] = IsEchoTest(request) ? Approved : InvalidTransaction;

        return new Message(request.Type.Response(), fields);
    }

    private static bool IsEchoTest(Message request) =>
        request.Type == MessageTypeIndicator.NetworkManagementRequest &&
        request.Fields.TryGetValue(70, out var code) && code == EchoTest;

    // Nothing in the message can be trusted but, perhaps, its first four bytes.
    private static Message? FormatErrorResponse(ReadOnlySpan<byte> bytes)
    {
        MessageTypeIndicator type;
        try
        {
            type = MessageTypeIndicator.Read(bytes);
        }
        catch (MessageFormatException)
        {
            return null;
        }

        return type.ExpectsResponse
            ? new Message(type.Response(), new Dictionary<int, string> { [39] = FormatError })
            : null;
    }
}
