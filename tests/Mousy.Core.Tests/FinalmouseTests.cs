using Mousy.Core;
using Mousy.Core.Protocols.Finalmouse;

namespace Mousy.Core.Tests;

// Reply vectors from OpenMouse src/drivers/finalmouse/protocol.test.ts lines 26-44, 163-164 and 201 (commit 69cc6b9), with
// the report id Windows keeps at byte 0. No capture of a real Finalmouse exists.
public sealed class FinalmouseTests
{
    private const ushort UltralightXReceiver = 0x0100;
    private const ushort StarlightXReceiver = 0x0300;
    private const ushort StarlightXOnCable = 0x0310;
    private static readonly string Padding = new('0', 120);
    private static readonly string UltralightWakeAll = "0402E000" + Padding;
    private static readonly string UltralightLiftOff = "04029500" + Padding;
    private static readonly string StarlightWakeAll = "0102E000" + Padding;

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.MotionSync, 1, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Fact]
    public void BuildRequest_WakeAll_IsReportIdLengthTwoFlaggedCommandNoPayloadPaddedTo64Bytes()
    {
        Convert.ToHexString(FinalmouseProtocol.BuildRequest(0x04, FinalmouseProtocol.WakeAll)).Should().Be(UltralightWakeAll);
    }

    [Theory]
    [InlineData("050403024006", 1600)]
    [InlineData("020410024006", 1600)]
    public void ParseReply_DpiFromEitherModel_DecodesSixteenHundred(string hex, int expected)
    {
        byte[] report = Convert.FromHexString(hex);

        FinalmouseReply? reply = FinalmouseProtocol.ParseReply(report, report[0], FinalmouseProtocol.Dpi);

        FinalmouseProtocol.DecodeUInt16(reply?.Payload ?? [0, 0]).Should().Be(expected);
    }

    [Theory]
    [InlineData("020403024006")]
    [InlineData("050404024006")]
    [InlineData("0504030140")]
    [InlineData("050303024006")]
    [InlineData("0504030240")]
    [InlineData("050403")]
    public void ParseReply_OtherReportCommandOrShortPayload_ReturnsNull(string hex)
    {
        FinalmouseProtocol.ParseReply(Convert.FromHexString(hex), 0x05, FinalmouseProtocol.Dpi).Should().BeNull();
    }

    [Fact]
    public void DecodeFirmware_TerminatedAscii_DropsTheTerminator()
    {
        FinalmouseProtocol.DecodeFirmware([49, 46, 50, 46, 51, 0]).Should().Be("1.2.3");
    }

    [Theory]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(3, null)]
    [InlineData(0, null)]
    public void DecodeLiftOff_Stop_IsItsTenthsOfAMillimetreOrNull(int stop, int? expected)
    {
        FinalmouseProtocol.DecodeLiftOff([(byte)stop]).Should().Be(expected);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(2900, 0)]
    [InlineData(3000, 0)]
    [InlineData(3620, 5)]
    [InlineData(3700, 18)]
    [InlineData(3880, 50)]
    [InlineData(4380, 100)]
    [InlineData(4500, 100)]
    public void PercentOfMillivolts_Voltage_FollowsXpanelCalibration(int millivolts, int expected)
    {
        FinalmouseProtocol.PercentOfMillivolts(millivolts).Should().Be(expected);
    }

    [Theory]
    [InlineData(38, "4C440F", 76)]
    [InlineData(38, "65440F", null)]
    [InlineData(5, "280F", 50)]
    public void DecodeBattery_StateOfChargeOrVoltage_IsItsPercent(int command, string payloadHex, int? expected)
    {
        FinalmouseReply battery = new((byte)command, Convert.FromHexString(payloadHex));

        FinalmouseProtocol.DecodeBattery(battery, new FinalmouseReply(37, [1])).Should().Be(new BatteryStatus(expected, IsCharging: true));
    }

    [Theory]
    [InlineData("0402E0", CommandKind.Read)]
    [InlineData("040295", CommandKind.Read)]
    [InlineData("0102E0", CommandKind.Read)]
    [InlineData("010295", CommandKind.Forbidden)]
    [InlineData("02028A", CommandKind.Forbidden)]
    [InlineData("040281", CommandKind.Forbidden)]
    [InlineData("040288", CommandKind.Forbidden)]
    [InlineData("040491024001", CommandKind.Forbidden)]
    [InlineData("0403950102", CommandKind.Forbidden)]
    [InlineData("0402E001", CommandKind.Forbidden)]
    [InlineData("040260", CommandKind.Forbidden)]
    [InlineData("0402A8", CommandKind.Forbidden)]
    [InlineData("0402B0", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedPayloadFreeRequestsPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[FinalmouseProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new FinalmouseCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new FinalmouseCommandPolicy().Classify(Convert.FromHexString("0402E000")).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_UltralightXBurst_DecodesEveryField()
    {
        using FakeReportTransport transport = new();
        transport.Answer(UltralightWakeAll, "050403024006", "05040402401F", "05040502280F", "0503250100", "05080C06312E322E3300", "0503120101");
        transport.Answer(UltralightLiftOff, "0503150102");
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[UltralightXReceiver], isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.2.3",
            new BatteryStatus(50, IsCharging: false),
            [new DpiStage(1600, 1600)],
            ActiveDpiStage: 0,
            PollingRateHz: 8000,
            new MouseLimits(50, 26000, 1, [500, 1000, 2000, 4000, 8000]),
            [new(DeviceFeature.LiftOffDistance, 20, [10, 20]), new(DeviceFeature.MotionSync, 1, [0, 1])]));
        transport.Sent.Should().HaveCount(7);
    }

    [Fact]
    public async Task ReadStatusAsync_StarlightXBurst_ReadsNoLiftOffOrMotionSync()
    {
        using FakeReportTransport transport = new();
        transport.Answer(StarlightWakeAll, "020410024006", "02041102E803", "020526034C440F", "0203250101");
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[StarlightXReceiver], isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            null, new BatteryStatus(76, IsCharging: true), [new DpiStage(1600, 1600)], ActiveDpiStage: 0, PollingRateHz: 1000, new MouseLimits(50, 26000, 1, []), []));
        transport.Sent.Select(Convert.ToHexString).Should().OnlyContain(request => request == StarlightWakeAll);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRequest()
    {
        using FakeReportTransport transport = new();
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[UltralightXReceiver], isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadStatusAsync_NoPollingReply_ThrowsDeviceNotResponding()
    {
        using FakeReportTransport transport = new();
        transport.Answer(UltralightWakeAll, "050403024006");
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[UltralightXReceiver], isReceiver: true);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadReceiverAsync_Link_IsAnEmptyReceiverOnlyForAReceiver(bool isReceiver)
    {
        using FakeReportTransport transport = new();
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[StarlightXOnCable], isReceiver);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        (receiver is not null).Should().Be(isReceiver);
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRefusedWithoutSending(string method, Func<IMouseDriver, Func<Task>> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        using FakeReportTransport transport = new();
        using FinalmouseDriver driver = new(transport, FinalmouseProtocol.Models[UltralightXReceiver], isReceiver: true);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_UltralightXReceiverWithItsVendorCollection_OpensOnlyThatCollection()
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new FinalmouseFamily().Create(Detected(UltralightXReceiver, 0xFF00), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<FinalmouseDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(0xFF00);
    }

    [Theory]
    [InlineData(0x0102, 0xFF00)]
    [InlineData(0x0100, 0x0001)]
    public void Create_UnclaimedIdOrNoVendorCollection_IsNull(int productId, int usagePage)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new FinalmouseFamily().Create(Detected((ushort)productId, (ushort)usagePage), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryFinalmouseId_IsReadOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x361D).Should().HaveCount(5).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated));
    }

    private static DetectedDevice Detected(ushort productId, ushort usagePage) =>
        new(0x361D, productId, "Finalmouse", DeviceKind.Mouse, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#col02", 0x361D, productId, 0, usagePage, 0x01, "Finalmouse", 0, 0, 64, 64)]);
}
