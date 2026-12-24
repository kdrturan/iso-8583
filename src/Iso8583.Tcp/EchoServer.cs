using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Iso8583.Tcp;

/// <summary>
/// Listens on 127.0.0.1 and answers what <see cref="EchoResponder"/> says to every frame, on every connection, until
/// it is disposed. A connection stays open across messages, and one peer's trouble never stops the others.
/// </summary>
/// <remarks>
/// Every connection speaks the one <see cref="Specification"/> the server was started with: what the peer sends is
/// never guessed from its bytes. It listens on the loopback address only, so the lab is not reachable from a network.
/// </remarks>
public sealed class EchoServer : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly Specification _specification;
    private readonly Action<string> _log;
    private readonly CancellationTokenSource _stopping = new();
    private readonly ConcurrentBag<Task> _connections = [];
    private readonly Task _accepting;

    private EchoServer(Specification specification, int port, Action<string>? log)
    {
        _specification = specification;
        _log = log ?? (_ => { });
        _listener = new TcpListener(IPAddress.Loopback, port);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _accepting = AcceptAsync(_stopping.Token);
    }

    /// <summary>The port it listens on: the one asked for, or the one the system chose for 0.</summary>
    public int Port { get; }

    /// <param name="specification">How every message on every connection is read and written.</param>
    /// <param name="port">0 lets the system choose a free port, as the tests do.</param>
    /// <param name="log">Told about connections and messages, with card numbers masked.</param>
    /// <exception cref="SocketException">The port is taken.</exception>
    public static EchoServer Start(Specification specification, int port = 0, Action<string>? log = null)
    {
        ArgumentNullException.ThrowIfNull(specification);

        return new EchoServer(specification, port, log);
    }

    /// <summary>Stops listening, closes every connection and waits until they are all closed.</summary>
    public async ValueTask DisposeAsync()
    {
        await _stopping.CancelAsync().ConfigureAwait(false);
        _listener.Stop();
        await _accepting.ConfigureAwait(false);
        await Task.WhenAll(_connections).ConfigureAwait(false);
        _stopping.Dispose();
    }

    private async Task AcceptAsync(CancellationToken stopping)
    {
        try
        {
            while (true)
            {
                var client = await _listener.AcceptTcpClientAsync(stopping).ConfigureAwait(false);
                _connections.Add(ServeAsync(client, stopping));
            }
        }
        catch (Exception error) when (stopping.IsCancellationRequested &&
                                      error is OperationCanceledException or SocketException or ObjectDisposedException)
        {
            // Stopped.
        }
    }

    private async Task ServeAsync(TcpClient client, CancellationToken stopping)
    {
        var peer = client.Client.RemoteEndPoint?.ToString() ?? "?";
        _log($"{peer} connected");

        try
        {
            using (client)
            {
                var stream = client.GetStream();
                while (await Frame.ReadAsync(stream, stopping).ConfigureAwait(false) is { } bytes)
                {
                    var response = EchoResponder.Respond(bytes, _specification, line => _log($"{peer} {line}"));
                    if (response is not null)
                    {
                        await Frame.WriteAsync(stream, response.ToBytes(_specification), stopping).ConfigureAwait(false);
                        _log($"{peer} -> {response}");
                    }
                }

                _log($"{peer} closed the connection");
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested)
        {
            // The server is stopping.
        }
        catch (IOException error)
        {
            // Also EndOfStreamException: the peer went away inside a frame. Nothing can be read after it.
            _log($"{peer} connection lost: {error.Message}");
        }
#pragma warning disable CA1031 // A bug met on one connection closes that connection, not the server.
        catch (Exception error)
#pragma warning restore CA1031
        {
            _log($"{peer} closed after an unexpected error, a bug: {error}");
        }
    }
}
