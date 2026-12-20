using Mousy.Core;
using Mousy.Core.Protocols.HyperX;

namespace Mousy.Core.Tests;

// Reply layouts from OpenMouse src/hyperx/universal.ts lines 244-505 (commit 69cc6b9), with the report id Windows keeps at
// byte 0. No capture of a real HyperX mouse exists.
public sealed class HyperXTests
{
    private const ushort Haste2SReceiver = 0x0BB8;
    private const string ThreeStageTable = "3302" + "08" + "07" + "01" + "0F00000000" + "1F00000000" + "3F00000000";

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
    public void BuildRequest_DpiTableRead_IsCommandSubLiveSlotPaddedTo64Bytes()
    {
        Convert.ToHexString(HyperXProtocol.BuildRequest(HyperXProtocol.DpiTable)).Should().Be(Report("320200"));
    }

    [Theory]
    [InlineData("1001", CommandKind.Read)]
    [InlineData("320200", CommandKind.Read)]
    [InlineData("5002", CommandKind.Read)]
    [InlineData("320201", CommandKind.Forbidden)]
    [InlineData("32010100", CommandKind.Forbidden)]
    [InlineData("3602", CommandKind.Forbidden)]
    [InlineData("2005", CommandKind.Forbidden)]
    [InlineData("5001", CommandKind.Forbidden)]
    [InlineData("4202", CommandKind.Forbidden)]
    [InlineData("100101", CommandKind.Forbidden)]
    [InlineData("1101", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedReadsWithTheirPayloadPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[HyperXProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new HyperXCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new HyperXCommandPolicy().Classify(Convert.FromHexString("1001")).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_AwakeMouse_DecodesEnabledStagesRateBatteryAndFirmware()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Report("320200"), Report(ThreeStageTable));
        transport.Answer(Report("1001"), Report("1101" + new string('0', 90) + "0111"));
        transport.Answer(Report("5002"), Report("5102" + "4B" + "01"));
        using HyperXDriver driver = new(transport);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.1.0.1",
            new BatteryStatus(75, IsCharging: true),
            [new DpiStage(800, 800), new DpiStage(1600, 1600), new DpiStage(3200, 3200)],
            ActiveDpiStage: 1,
            PollingRateHz: 1000,
            new MouseLimits(50, 26_000, 50, [125, 250, 500, 1000]),
            []));
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRequest()
    {
        using FakeReportTransport transport = new();
        using HyperXDriver driver = new(transport);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Theory]
    [InlineData("3302" + "03" + "01" + "00")]
    [InlineData("3302" + "08" + "00" + "00")]
    [InlineData("3302" + "08" + "03" + "02")]
    public void DecodeDpiTable_UnknownRateOrDisabledActiveSlot_ThrowsInvalidData(string replyHex)
    {
        ArgumentNullException.ThrowIfNull(replyHex);
        byte[] data = Convert.FromHexString(Report(replyHex))[1..];

        Action act = () => HyperXProtocol.DecodeDpiTable(data);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(100, 0, 100, false)]
    [InlineData(101, 2, null, false)]
    [InlineData(0, 1, 0, true)]
    public void DecodeBattery_PercentAndChargeCode_IsItsStatus(int percent, int chargeCode, int? expectedPercent, bool expectedCharging)
    {
        byte[] data = new byte[63];
        data[1] = (byte)percent;
        data[2] = (byte)chargeCode;

        HyperXProtocol.DecodeBattery(data).Should().Be(new BatteryStatus(expectedPercent, expectedCharging));
    }

    [Theory]
    [InlineData(0x01, 0x11, "1.1.0.1")]
    [InlineData(0x00, 0x00, null)]
    [InlineData(0x0A, 0x11, null)]
    public void DecodeFirmware_Bytes46And47_IsBcdVersionOrNull(int low, int high, string? expected)
    {
        byte[] data = new byte[63];
        data[46] = (byte)low;
        data[47] = (byte)high;

        HyperXProtocol.DecodeFirmware(data).Should().Be(expected);
    }

    [Fact]
    public async Task ReadReceiverAsync_AnyModel_IsNullWithoutSending()
    {
        using FakeReportTransport transport = new();
        using HyperXDriver driver = new(transport);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().BeNull();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRefusedWithoutSending(string method, Func<IMouseDriver, Func<Task>> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        using FakeReportTransport transport = new();
        using HyperXDriver driver = new(transport);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_Haste2SReceiverWithItsVendorCollection_OpensOnlyThatCollection()
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new HyperXFamily().Create(Detected(Haste2SReceiver, 0xFF90, 0xFF00), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<HyperXDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(0xFF90);
    }

    [Theory]
    [InlineData(0x0BB8, 0xFF00, 0x0001)]
    [InlineData(0x0F98, 0xFF90, 0xFF00)]
    [InlineData(0x0F8F, 0xFF00, 0x0001)]
    public void Create_UnlistedIdOrOtherModelsCollection_IsNull(int productId, int usagePage, int usage)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new HyperXFamily().Create(Detected((ushort)productId, (ushort)usagePage, (ushort)usage), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryHyperXId_IsReadOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x03F0).Should().HaveCount(4).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated));
    }

    // The report id, then 63 bytes zero padded.
    private static string Report(string reportHex) => reportHex.PadRight(HyperXProtocol.ReportLength * 2, '0');

    private static DetectedDevice Detected(ushort productId, ushort usagePage, ushort usage) =>
        new(0x03F0, productId, "HyperX", DeviceKind.Mouse, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#mi_02", 0x03F0, productId, 2, usagePage, usage, "HyperX", 0, 0, 64, 64)]);
}
