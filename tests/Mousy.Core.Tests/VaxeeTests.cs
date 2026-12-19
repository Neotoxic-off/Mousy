using Mousy.Core;
using Mousy.Core.Protocols.Vaxee;

namespace Mousy.Core.Tests;

// Replies measured on a VAXEE E1 behind its 3057:2001 receiver: OpenMouse docs/vaxee-testing.md lines 23-41.
public sealed class VaxeeTests
{
    private const ushort FourKReceiver = 0x2001;
    private const ushort E1OnCable = 0x1010;
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    [Fact]
    public void BuildRequest_DpiValueOfStage2_IsReportIdHeaderReadTypeLengthStageZeroPaddedTo64Bytes()
    {
        byte[] report = VaxeeProtocol.BuildRequest(VaxeeProtocol.ReadDpiValue, [0x02]);

        Convert.ToHexString(report).Should().Be("0E" + "A5040103" + "02" + new string('0', 116));
    }

    [Fact]
    public void BuildRequest_MoreDataThanTheCommandLength_Throws()
    {
        Action act = () => VaxeeProtocol.BuildRequest(VaxeeProtocol.ReadPollingRate, [0x01, 0x02]);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ParseReply_MeasuredMouseIdReply_DecodesTheE1()
    {
        byte[]? data = VaxeeProtocol.ParseReply(Hex("0EA50A01021010"), VaxeeProtocol.ReadMouseProductId, []);

        VaxeeProtocol.DecodeProductId(data ?? []).Should().Be(E1OnCable);
    }

    [Fact]
    public void ParseReply_MeasuredStage1Reply_Decodes400Dpi()
    {
        byte[]? data = VaxeeProtocol.ParseReply(Hex("0EA5040103019001"), VaxeeProtocol.ReadDpiValue, [0x01]);

        VaxeeProtocol.DecodeDpi(data ?? []).Should().Be(400);
    }

    [Theory]
    [InlineData("0EA5040103022003")]
    [InlineData("0EA5070101029001")]
    [InlineData("0EA5040301019001")]
    [InlineData("0EA50401")]
    [InlineData("00A5040103019001")]
    [InlineData("0EA50401020190")]
    public void ParseReply_OtherStageCommandTypeOrShortReply_ReturnsNull(string hex)
    {
        VaxeeProtocol.ParseReply(Convert.FromHexString(hex), VaxeeProtocol.ReadDpiValue, [0x01]).Should().BeNull();
    }

    [Theory]
    [InlineData(1, 500)]
    [InlineData(2, 1000)]
    [InlineData(5, 8000)]
    public void DecodePollingRate_Code_IsItsRate(byte code, int expected)
    {
        VaxeeProtocol.DecodePollingRate([code]).Should().Be(expected);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void DecodePollingRate_UnknownCode_Throws(byte code)
    {
        Action act = () => VaxeeProtocol.DecodePollingRate([code]);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(4, 8)]
    [InlineData(5, 0)]
    [InlineData(0, null)]
    [InlineData(6, null)]
    public void DecodeDebounce_Index_IsItsMillisecondsOrNull(byte index, int? expected)
    {
        VaxeeProtocol.DecodeDebounce([index]).Should().Be(expected);
    }

    [Theory]
    [InlineData(new byte[] { 1 }, 1, 0)]
    [InlineData(new byte[] { 2 }, 1, 0)]
    [InlineData(new byte[] { 3 }, 1, 1)]
    [InlineData(new byte[] { 4 }, 1, 1)]
    [InlineData(new byte[] { 5 }, 1, null)]
    [InlineData(new byte[] { 1, 1 }, 2, 1)]
    [InlineData(new byte[] { 0, 0 }, 2, 0)]
    [InlineData(new byte[] { 1, 2 }, 2, null)]
    public void DecodeMotionSync_OneOrTwoByteTracking_IsMotionSyncOrNull(byte[] data, int length, int? expected)
    {
        VaxeeRead read = length == 2 ? VaxeeProtocol.ReadTrackingTwoBytes : VaxeeProtocol.ReadTrackingOneByte;

        VaxeeProtocol.DecodeMotionSync(data, read).Should().Be(expected);
    }

    [Theory]
    [InlineData(7, 1, 35, true)]
    [InlineData(20, 0, 100, false)]
    [InlineData(21, 0, null, false)]
    public void DecodeBattery_StepsOfFivePercent_AreItsPercentOrNullAboveTwenty(byte steps, byte charging, int? percent, bool isCharging)
    {
        VaxeeProtocol.DecodeBattery([steps], [charging]).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Theory]
    [InlineData(0x2002, 2)]
    [InlineData(0x1015, 2)]
    [InlineData(0x2001, 1)]
    public void TrackingReadOf_ProductId_Is3954GenerationTwoBytes(int productId, int expectedLength)
    {
        VaxeeProtocol.TrackingReadOf((ushort)productId).Length.Should().Be((byte)expectedLength);
    }

    [Theory]
    [InlineData("0EA5070100", CommandKind.Read)]
    [InlineData("0EA50A0102", CommandKind.Read)]
    [InlineData("0EA5070201", CommandKind.Forbidden)]
    [InlineData("0EA5170100", CommandKind.Forbidden)]
    [InlineData("0EA5090101", CommandKind.Forbidden)]
    [InlineData("0EA50C0100", CommandKind.Forbidden)]
    [InlineData("0EB5070100", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedReadsPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[VaxeeProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new VaxeeCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new VaxeeCommandPolicy().Classify(Convert.FromHexString("0EA5070101")).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_MeasuredE1Replies_DecodesEveryField()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(MeasuredReplies);
        using VaxeeDriver driver = new VaxeeDriver(transport, FourKReceiver, isReceiver: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "0059",
            new BatteryStatus(35, IsCharging: false),
            [new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(800, 800), new DpiStage(3200, 3200)],
            ActiveDpiStage: 2,
            PollingRateHz: 1000,
            new MouseLimits(100, 26000, 50, [500, 1000, 2000, 4000]),
            [new(DeviceFeature.Debounce, 0, [0, 2, 3, 4, 8]), new(DeviceFeature.MotionSync, 0, [0, 1])]));
        transport.Sent.Should().HaveCount(MeasuredReplies.Length);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterThreeAttempts()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using VaxeeDriver driver = new VaxeeDriver(transport, FourKReceiver, isReceiver: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadStatusAsync_MouseStopsAnsweringMidRead_ThrowsDeviceNotResponding()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(Hex("0EA50201" + "0103"));
        using VaxeeDriver driver = new VaxeeDriver(transport, FourKReceiver, isReceiver: true, NoDelay);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Fact]
    public async Task ReadStatusAsync_MouseOnCable_SkipsBatteryAndChargingReads()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply([.. MeasuredReplies.Where(reply => reply[2] is not (0x0B or 0x10))]);
        using VaxeeDriver driver = new VaxeeDriver(transport, E1OnCable, isReceiver: false, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status!.Battery.Should().Be(new BatteryStatus(null, false));
        status.Limits.PollingRatesHz.Should().Equal(500, 1000);
        transport.Sent.Select(report => report[2]).Should().NotContain([0x0B, 0x10]);
    }

    [Fact]
    public async Task ReadReceiverAsync_Receiver_ReportsThePairedMouseId()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(Hex("0EA50A01" + "021010"));
        using VaxeeDriver driver = new VaxeeDriver(transport, FourKReceiver, isReceiver: true, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().Be(new ReceiverStatus(null, E1OnCable, []));
    }

    [Fact]
    public async Task ReadReceiverAsync_MouseOnCable_IsNullWithoutSending()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using VaxeeDriver driver = new VaxeeDriver(transport, E1OnCable, isReceiver: false, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().BeNull();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetPollingRateAsync_AnyValue_IsRejectedWithoutSending()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using VaxeeDriver driver = new VaxeeDriver(transport, FourKReceiver, isReceiver: true, NoDelay);

        Func<Task> act = () => driver.SetPollingRateAsync(1000, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryVaxeeId_IsReadOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x3057).Should().HaveCount(13).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated));
    }

    // Active stage, the four DPI stages, polling, battery, charging, click latency, tracking, firmware.
    private static byte[][] MeasuredReplies =>
        [
            Hex("0EA50201" + "0103"),
            Hex("0EA50401" + "03019001"),
            Hex("0EA50401" + "03022003"),
            Hex("0EA50401" + "03032003"),
            Hex("0EA50401" + "0304800C"),
            Hex("0EA50701" + "0102"),
            Hex("0EA50B01" + "0107"),
            Hex("0EA51001" + "0100"),
            Hex("0EA50501" + "0105"),
            Hex("0EA50801" + "0101"),
            Hex("0EA50101" + "025900"),
        ];

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
