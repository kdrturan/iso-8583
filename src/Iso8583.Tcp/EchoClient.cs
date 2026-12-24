using System.Globalization;
using System.Net.Sockets;

namespace Iso8583.Tcp;

/// <summary>
/// One connection to an echo server, for one echo at a time. Each echo test carries the next STAN, and only the
/// response with that STAN is taken as its answer.
/// </summary>
public sealed class EchoClient : IAsyncDisposable
{
    private readonly TcpClient _tcp;
    private readonly NetworkStream _stream;
    private readonly Specification _specification;
    private readonly TimeProvider _time;
    private readonly Action<string> _log;
    private int _stan;
    private bool _closed;

    private EchoClient(TcpClient tcp, Specification specification, TimeProvider time, Action<string> log)
    {
        _tcp = tcp;
        _stream = tcp.GetStream();
        _specification = specification;
        _time = time;
        _log = log;
    }

    /// <param name="host">The server's address.</param>
    /// <param name="port">The server's port.</param>
    /// <param name="specification">The same one the server speaks: it is agreed on, never guessed.</param>
    /// <param name="time">The clock that field 7 is read from.</param>
    /// <param name="log">Told what is sent and received, with card numbers masked.</param>
    /// <param name="cancellationToken">Stops the connecting.</param>
    /// <exception cref="SocketException">Nothing listens there.</exception>
    public static async Task<EchoClient> ConnectAsync(
        string host,
        int port,
        Specification specification,
        TimeProvider? time = null,
        Action<string>? log = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(specification);

        var tcp = new TcpClient();
        try
        {
            await tcp.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            tcp.Dispose();
            throw;
        }

        return new EchoClient(tcp, specification, time ?? TimeProvider.System, log ?? (_ => { }));
    }

    /// <summary>
    /// Sends an echo test (<c>0800</c>, field 70 = <c>301</c>) and waits for the <c>0810</c> with the same STAN.
    /// Responses with another STAN, late answers to an earlier echo, are passed over.
    /// </summary>
    /// <returns>The response. Field 39 says whether the server approved it.</returns>
    /// <exception cref="TimeoutException">
    /// No such response came in time. The connection is closed then: half a response may still be on its way, and
    /// the next frame could not be found.
    /// </exception>
    /// <exception cref="MessageFormatException">
    /// A response could not be read: the server speaks another specification. The connection is closed.
    /// </exception>
    /// <exception cref="IOException">The connection was lost. It is closed.</exception>
    /// <exception cref="InvalidOperationException">The connection was closed after an earlier failure.</exception>
    public async Task<Message> EchoAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        if (_closed)
        {
            throw new InvalidOperationException("The connection was closed after an echo failed; connect again.");
        }

        _stan = (_stan % 999_999) + 1;
        var stan = _stan.ToString("D6", CultureInfo.InvariantCulture);
        var request = new Message(
            MessageTypeIndicator.NetworkManagementRequest,
            new Dictionary<int, string>
            {
                [7] = _time.GetUtcNow().ToString("MMddHHmmss", CultureInfo.InvariantCulture),
                [11] = stan,
                [70] = EchoResponder.EchoTest,
            });

        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(timeout);
        try
        {
            await Frame.WriteAsync(_stream, request.ToBytes(_specification), deadline.Token).ConfigureAwait(false);
            _log($"-> {request}");

            while (true)
            {
                var bytes = await Frame.ReadAsync(_stream, deadline.Token).ConfigureAwait(false)
                            ?? throw new EndOfStreamException("The server closed the connection.");
                var response = Message.Read(bytes, _specification);
                _log($"<- {response}");

                if (response.Type == MessageTypeIndicator.NetworkManagementResponse &&
                    response.Fields.TryGetValue(11, out var answered) && answered == stan)
                {
                    return response;
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            Close();
            throw new TimeoutException($"No response to the echo test with STAN {stan} within {timeout.TotalSeconds} s.");
        }
        catch
        {
            Close();
            throw;
        }
    }

    public ValueTask DisposeAsync()
    {
        Close();
        return ValueTask.CompletedTask;
    }

    private void Close()
    {
        _closed = true;
        _stream.Dispose();
        _tcp.Dispose();
    }
}
