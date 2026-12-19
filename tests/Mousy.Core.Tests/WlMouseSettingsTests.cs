using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

// Write vectors from docs/protocols/wlmouse.md section 6 (profile 1 there, profile 2 here: byte 7).
public sealed class WlMouseSettingsTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;
    private static readonly byte[] ProfileTwo = Hex("00" + "A1000201" + "0085" + "02");

    [Theory]
    [InlineData(DeviceFeature.LiftOffDistance, 7, "A1000203018802010000", "A100020301880287", "000002020108" + "0287", "vector 7")]
    [InlineData(DeviceFeature.Debounce, 4, "A100020200880201", "A100020200880204", "000002020008" + "0204", "vector 9")]
    [InlineData(DeviceFeature.MotionSync, 1, "A100020201890200", "A100020201890201", "000002020109" + "0201", "vector 10")]
    [InlineData(DeviceFeature.AngleSnapping, 0, "A100020201840201", "A100020201840200", "000002020104" + "0200", "vector 11")]
    [InlineData(DeviceFeature.RippleControl, 1, "A1000202018A0200", "A1000202018A0201", "00000202010A" + "0201", "vector 12")]
    [InlineData(DeviceFeature.AngleTuning, -12, "A100020201940200", "A1000202019402F4", "000002020114" + "02F4", "vector 13")]
    [InlineData(DeviceFeature.SleepTimeout, 300, "A10002030087020078", "A1000203008702012C", "000002030007" + "02012C", "vector 14")]
    [InlineData(DeviceFeature.ButtonCombinations, 0, "A100020203810201", "A100020203810200", "000002020301" + "0200", "page 3")]
    public async Task SetSettingAsync_MouseSetting_WritesOnActiveProfileThenReadsBack(
        DeviceFeature feature, int value, string currentHex, string storedHex, string expectedWriteHex, string source)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Hex("00" + currentHex), Ack(expectedWriteHex), Hex("00" + storedHex));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetSettingAsync(feature, value, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
        Convert.ToHexString(transport.Sent[2]).Should().StartWith("00" + expectedWriteHex, source);
    }

    [Theory]
    [InlineData(DeviceFeature.ReceiverScreen, 0, "A1000001058601", "A1000001058600", "000000010506" + "00")]
    [InlineData(DeviceFeature.ReceiverDefaultScreen, 3, "A1000001058A01", "A1000001058A03", "00000001050A" + "03")]
    [InlineData(DeviceFeature.ReceiverDoubleTap, 1, "A1000003058C00", "A1000003058C01", "00000003050C" + "010102")]
    public async Task SetSettingAsync_ReceiverSetting_WritesWithoutProfileThenReadsBack(DeviceFeature feature, int value, string currentHex, string storedHex, string expectedWriteHex)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(Hex("00" + currentHex), Ack(expectedWriteHex), Hex("00" + storedHex));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetSettingAsync(feature, value, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(3);
        Convert.ToHexString(transport.Sent[1]).Should().StartWith("00" + expectedWriteHex);
    }

    [Fact]
    public async Task SetSettingAsync_AlreadySet_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Hex("00" + "A1000202" + "0189" + "0201"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetSettingAsync(DeviceFeature.MotionSync, 1, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(DeviceFeature.LiftOffDistance, 15)]
    [InlineData(DeviceFeature.Debounce, 16)]
    [InlineData(DeviceFeature.Debounce, -1)]
    [InlineData(DeviceFeature.AngleTuning, 31)]
    [InlineData(DeviceFeature.SleepTimeout, 45)]
    [InlineData(DeviceFeature.MotionSync, 2)]
    [InlineData(DeviceFeature.ReceiverDefaultScreen, 0)]
    public async Task SetSettingAsync_ValueOutsideChoices_ThrowsAndSendsNothing(DeviceFeature feature, int value)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetSettingAsync(feature, value, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(DeviceFeature.ButtonRemap, true)]
    [InlineData(DeviceFeature.ReceiverScreen, false)]
    public async Task SetSettingAsync_FeatureTheDeviceLacks_ThrowsNotSupportedAndSendsNothing(DeviceFeature feature, bool isWireless)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless, NoDelay);

        Func<Task> act = () => driver.SetSettingAsync(feature, 0, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<NotSupportedException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetSettingAsync_ReadBackDiffers_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Hex("00" + "A1000202" + "0189" + "0200"), Hex("00" + "A1000202" + "0109"), Hex("00" + "A1000202" + "0189" + "0200"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetSettingAsync(DeviceFeature.MotionSync, 1, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE kept MotionSync at 0 after writing 1.");
    }

    [Fact]
    public async Task SetSettingAsync_WritesDisabled_IsRejectedBeforeTheWrite()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Hex("00" + "A1000202" + "0189" + "0200"));
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetSettingAsync(DeviceFeature.MotionSync, 1, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(0x87, 7)]
    [InlineData(0x89, 9)]
    [InlineData(0x01, 10)]
    [InlineData(0x15, 15)]
    [InlineData(0x02, 20)]
    [InlineData(0x00, 0)]
    public void DecodeLiftOff_WireCode_IsTenthsOfAMillimetre(byte code, int tenths)
    {
        WlMouseProtocol.DecodeLiftOff(code).Should().Be(tenths);
    }

    [Theory]
    [InlineData("02012C", 300)]
    [InlineData("020000", 0)]
    [InlineData("02FF00", 0)]
    [InlineData("02FFFF", 0)]
    [InlineData("02FEFF", 0xFEFF)]
    public void DecodeSleep_Seconds_ZeroOrDisabledRangeIsNever(string payloadHex, int seconds)
    {
        WlMouseProtocol.DecodeSleep(Hex(payloadHex)).Should().Be(seconds);
    }

    [Fact]
    public void EncodeSleep_Never_IsFFFF()
    {
        WlMouseProtocol.EncodeSleep(0).Should().Equal(0xFF, 0xFF);
    }

    [Fact]
    public void DecodePairedProduct_ShortReply_IsNull()
    {
        WlMouseProtocol.DecodePairedProduct([0x02, 0x00, 0x00]).Should().BeNull();
    }

    // The reply to a write echoes its header with the OK status.
    private static byte[] Ack(string writeHex) => Hex("00A1" + writeHex[2..]);

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
