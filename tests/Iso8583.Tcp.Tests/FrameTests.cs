using Iso8583.Tcp;

namespace Iso8583.Tcp.Tests;

public sealed class FrameTests
{
    [Theory]
    [InlineData(39, 0x00, 0x27)] // the binary echo
    [InlineData(108, 0x00, 0x6C)] // the ASCII authorization request
    [InlineData(300, 0x01, 0x2C)] // 1 × 256 + 44: the high byte comes first
    [InlineData(65535, 0xFF, 0xFF)]
    [InlineData(0, 0x00, 0x00)]
    public async Task The_length_comes_first_in_two_bytes_big_endian(int length, byte high, byte low)
    {
        var stream = new MemoryStream();

        await Frame.WriteAsync(stream, new byte[length], TestContext.Current.CancellationToken);

        var written = stream.ToArray();
        written.Length.ShouldBe(2 + length);
        written[0].ShouldBe(high);
        written[1].ShouldBe(low);
    }

    [Fact]
    public async Task A_message_longer_than_two_bytes_can_say_is_refused() =>
        await Should.ThrowAsync<ArgumentException>(async () =>
            await Frame.WriteAsync(new MemoryStream(), new byte[65536], TestContext.Current.CancellationToken));

    [Fact]
    public async Task What_is_written_is_read()
    {
        var stream = new MemoryStream();
        await Frame.WriteAsync(stream, "0800"u8.ToArray(), TestContext.Current.CancellationToken);
        stream.Position = 0;

        var message = await Frame.ReadAsync(stream, TestContext.Current.CancellationToken);

        message.ShouldBe("0800"u8.ToArray());
    }

    // The trap: asking for 6 bytes, a read may return 1. Reading a frame with a single read would cut it.
    [Fact]
    public void One_read_may_return_fewer_bytes_than_asked_for()
    {
        var stream = new TrickleStream([0x00, 0x04, .. "0800"u8]);

        stream.Read(new byte[6]).ShouldBe(1);
    }

    [Fact]
    public async Task A_message_that_comes_one_byte_at_a_time_is_read_whole()
    {
        var stream = new TrickleStream([0x00, 0x04, .. "0800"u8]);

        var message = await Frame.ReadAsync(stream, TestContext.Current.CancellationToken);

        message.ShouldBe("0800"u8.ToArray());
    }

    [Fact]
    public async Task Messages_that_come_stuck_together_are_read_one_by_one()
    {
        var stream = new MemoryStream([0x00, 0x04, .. "0800"u8, 0x00, 0x03, .. "301"u8]);

        (await Frame.ReadAsync(stream, TestContext.Current.CancellationToken)).ShouldBe("0800"u8.ToArray());
        (await Frame.ReadAsync(stream, TestContext.Current.CancellationToken)).ShouldBe("301"u8.ToArray());
        (await Frame.ReadAsync(stream, TestContext.Current.CancellationToken)).ShouldBeNull();
    }

    [Fact]
    public async Task A_connection_closed_between_two_messages_is_the_end() =>
        (await Frame.ReadAsync(new MemoryStream(), TestContext.Current.CancellationToken)).ShouldBeNull();

    [Theory]
    [InlineData(new byte[] { 0x00 })] // inside the length
    [InlineData(new byte[] { 0x00, 0x05, 0x30, 0x38 })] // 2 of the 5 bytes announced
    public async Task A_connection_closed_inside_a_frame_is_refused(byte[] bytes) =>
        await Should.ThrowAsync<EndOfStreamException>(async () =>
            await Frame.ReadAsync(new TrickleStream(bytes), TestContext.Current.CancellationToken));
}
