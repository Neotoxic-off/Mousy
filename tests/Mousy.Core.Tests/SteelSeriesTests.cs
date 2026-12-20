using Mousy.Core;
using Mousy.Core.Protocols.SteelSeries;

namespace Mousy.Core.Tests;

// Commands and reply layouts from rivalcfg rivalcfg/devices/*.py (commit 189ff05), with the report id 0 Windows keeps at
// byte 0. No capture of a real SteelSeries mouse exists.
public sealed class SteelSeriesTests
{
    private const ushort SteelSeriesVendorId = 0x1038;
    private const ushort Aerox3WirelessOnCable = 0x183A;
    private const ushort Aerox3WirelessReceiver = 0x1838;
    private const ushort Rival3 = 0x1824;
    private const ushort Rival3Wireless = 0x1830;
    private const int ReportLength = 65;

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.SleepTimeout, 60, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Fact]
    public void BuildRequest_Command_IsReportIdZeroThenCommandPaddedToTheReportLength()
    {
        byte[] request = SteelSeriesProtocol.BuildRequest([0xAA, 0x01], ReportLength);

        request.Should().HaveCount(ReportLength);
        Convert.ToHexString(request).Should().Be(Request("AA01"));
    }

    [Theory]
    [InlineData(0x0B, 50, false)]
    [InlineData(0x8B, 50, true)]
    [InlineData(0x01, 0, false)]
    [InlineData(0x15, 100, false)]
    [InlineData(0x7F, 100, false)]
    [InlineData(0x80, null, true)]
    [InlineData(0x00, null, false)]
    public void DecodeSteppedBattery_StatusByte_IsStepsOfFiveCappedAtOneHundred(int status, int? percent, bool isCharging)
    {
        SteelSeriesProtocol.DecodeSteppedBattery([0xD2, (byte)status]).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Theory]
    [InlineData("320000", 50, false)]
    [InlineData("640001", 100, true)]
    [InlineData("000000", 0, false)]
    [InlineData("650000", null, false)]
    public void DecodePercentBattery_Reply_IsByteZeroPercentAndByteTwoCharging(string dataHex, int? percent, bool isCharging)
    {
        SteelSeriesProtocol.DecodePercentBattery(Convert.FromHexString(dataHex)).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Fact]
    public void DecodeFirmware_TwoBytes_IsDecimalJoinedByADot()
    {
        SteelSeriesProtocol.DecodeFirmware([0x01, 0x21]).Should().Be("1.33");
    }

    [Theory]
    [InlineData("000B")]
    [InlineData("01D20B")]
    [InlineData("")]
    public void ReplyData_OtherReportIdOrTooShort_IsNull(string reportHex)
    {
        SteelSeriesProtocol.ReplyData(Convert.FromHexString(reportHex), 2).Should().BeNull();
    }

    [Theory]
    [InlineData(Aerox3WirelessReceiver, "D2", CommandKind.Read)]
    [InlineData(Aerox3WirelessReceiver, "92", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "92", CommandKind.Read)]
    [InlineData(Aerox3WirelessOnCable, "D2", CommandKind.Forbidden)]
    [InlineData(Rival3, "1000", CommandKind.Read)]
    [InlineData(Rival3Wireless, "AA01", CommandKind.Read)]
    [InlineData(Rival3Wireless, "9000", CommandKind.Read)]
    [InlineData(Rival3Wireless, "1000", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "91", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessReceiver, "D1", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "1100", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessReceiver, "5100", CommandKind.Forbidden)]
    [InlineData(Rival3, "09", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "2D01", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "2B00", CommandKind.Forbidden)]
    [InlineData(Aerox3WirelessOnCable, "9201", CommandKind.Forbidden)]
    public void CommandPolicy_Request_OnlyTheModelsOwnReadsPass(int productId, string commandHex, CommandKind expected)
    {
        ArgumentNullException.ThrowIfNull(commandHex);
        SteelSeriesCommandPolicy policy = new(Model((ushort)productId), ReportLength);

        policy.Classify(Convert.FromHexString(Request(commandHex))).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_ReadOfAnotherLength_IsForbidden()
    {
        new SteelSeriesCommandPolicy(Model(Aerox3WirelessOnCable), ReportLength).Classify([0x00, 0x92]).Should().Be(CommandKind.Forbidden);
    }

    [Theory]
    [InlineData(Aerox3WirelessReceiver, "D2", "00D28B")]
    [InlineData(Aerox3WirelessOnCable, "92", "00928B")]
    public async Task ReadStatusAsync_SteppedBattery_IsTheOnlyReadAndCarriesNoDpi(int productId, string commandHex, string replyHex)
    {
        ArgumentNullException.ThrowIfNull(commandHex);
        using FakeReportTransport transport = new();
        transport.Answer(Request(commandHex), replyHex);
        using SteelSeriesDriver driver = Driver(transport, (ushort)productId, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(null, new BatteryStatus(50, IsCharging: true), [], ActiveDpiStage: 0, PollingRateHz: 0, new MouseLimits(0, 0, 0, []), []));
        transport.Sent.Select(Convert.ToHexString).Should().Equal(Request(commandHex));
    }

    [Fact]
    public async Task ReadStatusAsync_Rival3Wireless_ReadsBatteryAndFirmware()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Request("AA01"), "00320001");
        transport.Answer(Request("9000"), "000121");
        using SteelSeriesDriver driver = Driver(transport, Rival3Wireless, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().NotBeNull();
        (status?.Firmware, status?.Battery).Should().Be(("1.33", new BatteryStatus(50, IsCharging: true)));
    }

    [Fact]
    public async Task ReadStatusAsync_Rival3_ReadsFirmwareWithAnUnknownBattery()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Request("1000"), "000025");
        using SteelSeriesDriver driver = Driver(transport, Rival3, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        (status?.Firmware, status?.Battery).Should().Be(("0.37", new BatteryStatus(null, IsCharging: false)));
    }

    [Theory]
    [InlineData(Aerox3WirelessReceiver)]
    [InlineData(Rival3Wireless)]
    [InlineData(Rival3)]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRequest(int productId)
    {
        using FakeReportTransport transport = new();
        using SteelSeriesDriver driver = Driver(transport, (ushort)productId, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ReadReceiverAsync_Link_IsAnEmptyReceiverOnlyForAReceiver(bool isReceiver)
    {
        using FakeReportTransport transport = new();
        using SteelSeriesDriver driver = Driver(transport, Aerox3WirelessReceiver, isReceiver);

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
        using SteelSeriesDriver driver = Driver(transport, Aerox3WirelessReceiver, isReceiver: true);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_CatalogIdWithItsVendorCollectionOnInterfaceThree_OpensOnlyThatCollection()
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new SteelSeriesFamily().Create(Detected(Aerox3WirelessReceiver, 0xFFC0, 3), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<SteelSeriesDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(0xFFC0);
    }

    [Theory]
    [InlineData(0x1836, 0xFFC0, 3)]
    [InlineData(Rival3, 0xFFC0, 3)]
    [InlineData(Rival3Wireless, 0xFFC0, 3)]
    [InlineData(Aerox3WirelessReceiver, 0x000C, 3)]
    [InlineData(Aerox3WirelessReceiver, 0xFFC0, 0)]
    public void Create_UnlistedIdOrNoVendorCollectionOnInterfaceThree_IsNull(int productId, int usagePage, int interfaceNumber)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new SteelSeriesFamily().Create(Detected((ushort)productId, (ushort)usagePage, interfaceNumber), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EverySteelSeriesId_IsReadOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == SteelSeriesVendorId).Should().HaveCount(2).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated));
    }

    private static string Request(string commandHex) => "00" + commandHex.PadRight((ReportLength - 1) * 2, '0');

    // The Rival 3 and Rival 3 Wireless wait for proof outside the catalog; their rivalcfg reads (rival3.py lines 148-152,
    // rival3_wireless.py lines 71-86) stay tested here.
    private static SteelSeriesModel Model(ushort productId) => productId switch
    {
        Rival3 => new(null, SteelSeriesProtocol.Firmware(0x10)),
        Rival3Wireless => new(SteelSeriesProtocol.PercentBattery, SteelSeriesProtocol.Firmware(0x90)),
        _ => DeviceCatalog.SteelSeriesModelOf(SteelSeriesVendorId, productId) ?? throw new ArgumentOutOfRangeException(nameof(productId)),
    };

    private static SteelSeriesDriver Driver(FakeReportTransport transport, ushort productId, bool isReceiver) =>
        new(transport, Model(productId), ReportLength, isReceiver);

    private static DetectedDevice Detected(ushort productId, ushort usagePage, int interfaceNumber) =>
        new(SteelSeriesVendorId, productId, "SteelSeries", DeviceKind.Mouse, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#mi_03", SteelSeriesVendorId, productId, interfaceNumber, usagePage, 0x01, "SteelSeries", 0, 0, ReportLength, ReportLength)]);
}
