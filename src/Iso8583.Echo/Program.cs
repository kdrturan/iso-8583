using System.Diagnostics;
using System.Globalization;
using System.Net.Sockets;
using Iso8583;
using Iso8583.Tcp;

// Two terminals:
//   dotnet run --project src/Iso8583.Echo -- server [port] [--binary]
//   dotnet run --project src/Iso8583.Echo -- client [port] [count] [--binary]
// Both sides must be started with or without --binary: the bitmap encoding is agreed on, not guessed.

var binary = args.Contains("--binary");
var rest = args.Where(argument => argument != "--binary").ToArray();
var specification = binary ? Specification.Lab1987.WithBitmapEncoding(BitmapEncoding.Binary) : Specification.Lab1987;
var encoding = binary ? "binary" : "ASCII";

return rest switch
{
    ["server", .. var options] => await ServeAsync(Number(options, 0, 8583)),
    ["client", .. var options] => await EchoAsync(Number(options, 0, 8583), Number(options, 1, 3)),
    _ => Usage(),
};

async Task<int> ServeAsync(int port)
{
    using var stop = new CancellationTokenSource();
    Console.CancelKeyPress += (_, press) =>
    {
        press.Cancel = true;
        stop.Cancel();
    };

    await using var server = EchoServer.Start(specification, port, Log);
    Console.WriteLine($"Listening on 127.0.0.1:{server.Port}, {encoding} bitmap. Ctrl+C stops.");

    await Task.Delay(Timeout.Infinite, stop.Token).ContinueWith(_ => { }, TaskScheduler.Default);
    Console.WriteLine("Stopping.");
    return 0;
}

async Task<int> EchoAsync(int port, int count)
{
    try
    {
        await using var client = await EchoClient.ConnectAsync("127.0.0.1", port, specification, log: Log);
        Console.WriteLine($"Connected to 127.0.0.1:{port}, {encoding} bitmap.");

        for (var i = 0; i < count; i++)
        {
            var watch = Stopwatch.StartNew();
            var response = await client.EchoAsync(TimeSpan.FromSeconds(5));
            Console.WriteLine($"   field 39 = {response[39]}, {watch.Elapsed.TotalMilliseconds:F1} ms");
            await Task.Delay(TimeSpan.FromSeconds(1));
        }

        return 0;
    }
    catch (Exception error) when (error is SocketException or TimeoutException or MessageFormatException or IOException)
    {
        Console.Error.WriteLine($"Echo failed: {error.Message}");
        return 1;
    }
}

static int Number(string[] options, int index, int otherwise) =>
    options.Length > index ? int.Parse(options[index], CultureInfo.InvariantCulture) : otherwise;

static void Log(string line) => Console.WriteLine($"{DateTime.Now:HH:mm:ss.fff} {line}");

static int Usage()
{
    Console.Error.WriteLine("dotnet run --project src/Iso8583.Echo -- server [port] [--binary]");
    Console.Error.WriteLine("dotnet run --project src/Iso8583.Echo -- client [port] [count] [--binary]");
    return 2;
}
