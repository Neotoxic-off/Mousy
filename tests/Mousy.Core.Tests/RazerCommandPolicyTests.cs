using Mousy.Core;
using Mousy.Core.Protocols.Razer;

namespace Mousy.Core.Tests;

// docs/protocols/razer.md sections 6 (the 11 reads) and 8 (writes to block).
public sealed class RazerCommandPolicyTests
{
    private readonly RazerCommandPolicy _policy = new();

    [Theory]
    [InlineData(0x00, 0x81, 0x02)]
    [InlineData(0x00, 0x82, 0x16)]
    [InlineData(0x00, 0x84, 0x02)]
    [InlineData(0x00, 0x85, 0x01)]
    [InlineData(0x00, 0xC0, 0x02)]
    [InlineData(0x04, 0x85, 0x07)]
    [InlineData(0x04, 0x86, 0x26)]
    [InlineData(0x07, 0x80, 0x02)]
    [InlineData(0x07, 0x81, 0x02)]
    [InlineData(0x07, 0x83, 0x02)]
    [InlineData(0x07, 0x84, 0x02)]
    public void Classify_SpecRead_IsRead(byte commandClass, byte id, byte dataSize)
    {
        _policy.Classify(RazerProtocol.BuildRequest(new RazerCommand(commandClass, id, dataSize), 0x1F, [])).Should().Be(CommandKind.Read);
    }

    [Fact]
    public void Reads_AreExactlyTheElevenOfTheSpec()
    {
        RazerProtocol.Reads.Should().HaveCount(11);
    }

    [Theory]
    [InlineData(0x00, 0x04, 0x02)] // device mode: driver or factory test mode
    [InlineData(0x00, 0x41, 0x04)] // HyperPolling dongle pairing, step 2
    [InlineData(0x00, 0x42, 0x02)] // HyperPolling dongle unpair
    [InlineData(0x00, 0x46, 0x01)] // HyperPolling dongle pairing, step 1
    [InlineData(0x00, 0x05, 0x01)] // legacy polling
    [InlineData(0x00, 0x40, 0x02)] // extended polling
    [InlineData(0x04, 0x05, 0x07)] // DPI
    [InlineData(0x04, 0x06, 0x26)] // DPI stage table
    [InlineData(0x04, 0x01, 0x03)] // byte DPI
    [InlineData(0x07, 0x01, 0x01)] // low battery threshold
    [InlineData(0x07, 0x03, 0x02)] // idle time
    [InlineData(0x02, 0x0C, 0x0A)] // button mapping
    [InlineData(0x0B, 0x05, 0x04)] // lift-off
    [InlineData(0x03, 0x00, 0x03)] // lighting
    [InlineData(0x00, 0xFF, 0x02)] // unknown read
    [InlineData(0x00, 0x81, 0x10)] // firmware read with another data size
    [InlineData(0x00, 0xC0, 0x01)] // extended polling read with openrazer's data size
    public void Classify_WriteOrUnlistedCommand_IsForbidden(byte commandClass, byte id, byte dataSize)
    {
        _policy.Classify(RazerProtocol.BuildRequest(new RazerCommand(commandClass, id, dataSize), 0x1F, [])).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public void Classify_FrameWithoutReportId_IsForbidden()
    {
        _policy.Classify(RazerProtocol.BuildRequest(RazerProtocol.ReadFirmware, 0x1F, []).AsSpan(1)).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public void Classify_OtherReportId_IsForbidden()
    {
        byte[] report = RazerProtocol.BuildRequest(RazerProtocol.ReadFirmware, 0x1F, []);
        report[0] = 0x01;

        _policy.Classify(report).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadOnlyFeatureExchange_ForbiddenCommand_IsRejectedBeforeAnyIo()
    {
        using FakeFeatureExchange device = new();
        using ReadOnlyFeatureExchange exchange = new(device, _policy);
        byte[] deviceMode = RazerProtocol.BuildRequest(new RazerCommand(0x00, 0x04, 0x02), 0x1F, [0x03, 0x00]);

        Func<Task> act = () => exchange.ExchangeAsync(deviceMode, TimeSpan.Zero, CancellationToken.None);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        device.Sent.Should().BeEmpty();
    }
}
