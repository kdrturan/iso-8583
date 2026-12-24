using System.Net;
using System.Net.Sockets;
using System.Text;
using Iso8583;
using Iso8583.Tcp;

namespace Iso8583.Tcp.Tests;

/// <summary>Real sockets on 127.0.0.1, each test on a port the system chose.</summary>
public sealed class EchoTcpTests
{
    private const string Echo = "0800" + "8220000000000000" + "0400000000000000" + "1218143005" + "000001" + "301";

    private static readonly Specification Lab = Specification.Lab1987;
    private static readonly Specification Binary = Specification.Lab1987.WithBitmapEncoding(BitmapEncoding.Binary);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(5);

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task An_echo_test_is_answered_with_the_same_stan_and_approved()
    {
        await using var server = EchoServer.Start(Lab);
        await using var client = await EchoClient.ConnectAsync(
            "127.0.0.1", server.Port, Lab, new FixedClock(new DateTimeOffset(2026, 12, 18, 14, 30, 5, TimeSpan.Zero)),
            cancellationToken: Cancel);

        var response = await client.EchoAsync(Patience, Cancel);

        response.Type.ShouldBe(MessageTypeIndicator.NetworkManagementResponse);
        response.Fields.ShouldBe(
            new Dictionary<int, string> { [7] = "1218143005", [11] = "000001", [39] = "00", [70] = "301" },
            ignoreOrder: true);
    }

    [Fact]
    public async Task The_connection_stays_open_for_the_next_echo()
    {
        await using var server = EchoServer.Start(Lab);
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", server.Port, Lab, cancellationToken: Cancel);

        for (var stan = 1; stan <= 3; stan++)
        {
            (await client.EchoAsync(Patience, Cancel))[11].ShouldBe($"00000{stan}");
        }
    }

    [Fact]
    public async Task Many_clients_are_answered_at_once()
    {
        await using var server = EchoServer.Start(Lab);

        var responses = await Task.WhenAll(Enumerable.Range(0, 10).Select(async _ =>
        {
            await using var client = await EchoClient.ConnectAsync("127.0.0.1", server.Port, Lab, cancellationToken: Cancel);
            return await client.EchoAsync(Patience, Cancel);
        }));

        responses.ShouldAllBe(response => response[39] == "00");
    }

    // TCP may cut a message anywhere. The server waits for the rest.
    [Theory]
    [InlineData(1)] // inside the length prefix
    [InlineData(2)] // right after it
    [InlineData(25)] // inside the secondary bitmap
    public async Task A_message_that_comes_in_two_pieces_is_read_whole(int cut)
    {
        await using var server = EchoServer.Start(Lab);
        using var tcp = await ConnectAsync(server.Port);
        var stream = tcp.GetStream();
        var frame = Framed(Echo);

        await stream.WriteAsync(frame.AsMemory(0, cut), Cancel);
        await stream.FlushAsync(Cancel);
        await Task.Delay(100, Cancel);
        await stream.WriteAsync(frame.AsMemory(cut), Cancel);

        (await ReadResponseAsync(stream))[39].ShouldBe("00");
    }

    [Fact]
    public async Task Two_messages_in_one_piece_get_two_responses()
    {
        await using var server = EchoServer.Start(Lab);
        using var tcp = await ConnectAsync(server.Port);
        var stream = tcp.GetStream();

        byte[] both = [.. Framed(Echo), .. Framed(Echo.Replace("000001301", "000002301", StringComparison.Ordinal))];

        await stream.WriteAsync(both, Cancel);

        (await ReadResponseAsync(stream))[11].ShouldBe("000001");
        (await ReadResponseAsync(stream))[11].ShouldBe("000002");
    }

    [Fact]
    public async Task A_broken_message_gets_a_format_error_and_the_connection_stays_open()
    {
        await using var server = EchoServer.Start(Lab);
        using var tcp = await ConnectAsync(server.Port);
        var stream = tcp.GetStream();

        await stream.WriteAsync(Framed("0800XYZ"), Cancel);
        var refused = await ReadResponseAsync(stream);

        await stream.WriteAsync(Framed(Echo), Cancel);
        var approved = await ReadResponseAsync(stream);

        refused.Type.ShouldBe(MessageTypeIndicator.NetworkManagementResponse);
        refused[39].ShouldBe("30");
        approved[39].ShouldBe("00");
    }

    [Fact]
    public async Task A_peer_that_goes_away_inside_a_message_does_not_stop_the_server()
    {
        await using var server = EchoServer.Start(Lab);

        using (var tcp = await ConnectAsync(server.Port))
        {
            byte[] half = [0x00, 0x37, .. "0800822"u8]; // 7 of the 55 bytes announced
            await tcp.GetStream().WriteAsync(half, Cancel);
        }

        await using var client = await EchoClient.ConnectAsync("127.0.0.1", server.Port, Lab, cancellationToken: Cancel);
        (await client.EchoAsync(Patience, Cancel))[39].ShouldBe("00");
    }

    [Fact]
    public async Task A_server_that_does_not_answer_is_given_up_on()
    {
        using var silent = new TcpListener(IPAddress.Loopback, 0);
        silent.Start();
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", Port(silent), Lab, cancellationToken: Cancel);

        await Should.ThrowAsync<TimeoutException>(() => client.EchoAsync(TimeSpan.FromMilliseconds(200), Cancel));

        // Half a response could still come: the connection cannot be trusted any more.
        await Should.ThrowAsync<InvalidOperationException>(() => client.EchoAsync(Patience, Cancel));
    }

    [Fact]
    public async Task A_late_answer_to_another_echo_is_passed_over()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var server = AnswerLateThenRightAsync(listener);
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", Port(listener), Lab, cancellationToken: Cancel);

        var response = await client.EchoAsync(Patience, Cancel);

        response[11].ShouldBe("000001");
        await server;
    }

    [Fact]
    public async Task Both_sides_with_a_binary_bitmap_understand_each_other()
    {
        await using var server = EchoServer.Start(Binary);
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", server.Port, Binary, cancellationToken: Cancel);

        (await client.EchoAsync(Patience, Cancel))[39].ShouldBe("00");
    }

    // The client sends a binary bitmap, the server answers a format error with an ASCII one, and the client cannot
    // read that. The two sides find out at the first echo, before any money moves.
    [Fact]
    public async Task Sides_that_disagree_on_the_bitmap_find_out_at_the_first_echo()
    {
        await using var server = EchoServer.Start(Lab);
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", server.Port, Binary, cancellationToken: Cancel);

        await Should.ThrowAsync<MessageFormatException>(() => client.EchoAsync(Patience, Cancel));
    }

    private static async Task<TcpClient> ConnectAsync(int port)
    {
        var tcp = new TcpClient();
        await tcp.ConnectAsync(IPAddress.Loopback, port, Cancel);
        return tcp;
    }

    private static async Task<Message> ReadResponseAsync(Stream stream)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(Cancel);
        deadline.CancelAfter(Patience);
        var bytes = await Frame.ReadAsync(stream, deadline.Token);

        return Message.Read(bytes.ShouldNotBeNull(), Lab);
    }

    // First an 0810 for STAN 999999, as if an earlier echo had been answered late, then the right one.
    private static async Task AnswerLateThenRightAsync(TcpListener listener)
    {
        using var tcp = await listener.AcceptTcpClientAsync(Cancel);
        var stream = tcp.GetStream();
        var request = Message.Read((await Frame.ReadAsync(stream, Cancel)).ShouldNotBeNull(), Lab);

        foreach (var stan in new[] { "999999", request[11] })
        {
            var response = new Message(
                MessageTypeIndicator.NetworkManagementResponse,
                new Dictionary<int, string> { [7] = request[7], [11] = stan, [39] = "00", [70] = "301" });
            await Frame.WriteAsync(stream, response.ToBytes(Lab), Cancel);
        }
    }

    private static byte[] Framed(string text)
    {
        var message = Encoding.ASCII.GetBytes(text);
        return [(byte)(message.Length >> 8), (byte)message.Length, .. message];
    }

    private static int Port(TcpListener listener) => ((IPEndPoint)listener.LocalEndpoint).Port;

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
