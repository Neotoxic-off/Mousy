using Mousy.Core;
using Mousy.Core.Protocols.Keychron;

namespace Mousy.Core.Tests;

// Status and firmware vectors from OpenMouse src/drivers/keychron/mouse-8k-hid.test.ts lines 40-68, 211 and 253-281
// (commit 69cc6b9, the M6 fake), with the report id Windows keeps at byte 0. No capture of a real Keychron mouse exists.
public sealed class KeychronTests
{
    private const int KeychronVendorId = 0x3434;
    private const int M6 = 0xD060;

    // OpenMouse keychron-keyboard.test.ts line 10: a Keychron HE keyboard.
    private const int KeychronKeyboard = 0x040C;
    private const int StageCountIndex = 17;
    private const int LevelsUsbIndex = 3;
    private const int BatteryIndex = 20;
    private const int FirstGearIndex = 44;
    private const int PollingCountIndex = 50;

    // Profile 1, levels 10 21 32, stages 400 800 1600 3200 5000, lift-off 1 + motion sync, 3 stages, debounce 8, sleep 10,
    // battery 100 charging, gear table 0-5 (6 gears), 3 profiles, feature byte 53 = 04.
    private static readonly string StatusReply =
        "B40601102132900120034006800C88131103080AE4" + new string('0', 46) + "000102030405" + "0603000004" + new string('0', 18);

    private static readonly string FirmwareReply = "B40406312E302E3300" + new string('0', 110);
    private static readonly string StatusRequest = "B306" + new string('0', 124);
    private static readonly string FirmwareRequest = "B304" + new string('0', 124);
    private static readonly int[] AllRates = [125, 500, 1000, 2000, 4000, 8000];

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

    // Writes on 0xB3 (0x48 X/Y DPI, 0x52 button) and 0xB5 (0x40-0x4A settings), reads outside the allowlist (0x49, 0x62,
    // 0xB5 0x02), Keychron's DFU 0xAA, factory test 0xAB, factory reset 0xA7 0x11, and a read with a payload.
    public static TheoryData<string> ForbiddenPrefixes =>
    [
        "B30601", "B3040001", "B348", "B349", "B352", "B362", "B365", "B502", "B540", "B541", "B54A",
        "B3AA", "B3AB", "B3A711", "B5A711", "AA", "0006", "B406",
    ];

    [Theory]
    [InlineData("B306")]
    [InlineData("B304")]
    public void CommandPolicy_PayloadFreeStatusOrFirmware_IsRead(string prefixHex)
    {
        new KeychronCommandPolicy().Classify(Padded(prefixHex)).Should().Be(CommandKind.Read);
    }

    [Theory]
    [MemberData(nameof(ForbiddenPrefixes))]
    public void CommandPolicy_AnyOtherReport_IsForbidden(string prefixHex)
    {
        new KeychronCommandPolicy().Classify(Padded(prefixHex)).Should().Be(CommandKind.Forbidden);
    }

    [Theory]
    [InlineData(21)]
    [InlineData(63)]
    [InlineData(65)]
    public void CommandPolicy_StatusOfAnotherLength_IsForbidden(int length)
    {
        byte[] report = new byte[length];
        report[0] = KeychronProtocol.CommandReportId;
        report[1] = KeychronProtocol.Status;

        new KeychronCommandPolicy().Classify(report).Should().Be(CommandKind.Forbidden);
    }

    [Theory]
    [MemberData(nameof(ForbiddenPrefixes))]
    public async Task GuardedTransport_ForbiddenReport_IsRefusedWithoutSending(string prefixHex)
    {
        using FakeReportTransport inner = new();
        using GuardedReportTransport transport = new(inner, new KeychronCommandPolicy());

        Func<Task> act = () => transport.ExchangeAsync(Padded(prefixHex), _ => true, TimeSpan.FromSeconds(1), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        inner.Sent.Should().BeEmpty();
    }

    [Fact]
    public void BuildRequest_Status_IsReportB3CommandSixPaddedTo64Bytes()
    {
        Convert.ToHexString(KeychronProtocol.BuildRequest(KeychronProtocol.Status)).Should().Be(StatusRequest);
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(5, 5)]
    public void DecodeStatus_StageCountByte_KeepsOneToFiveStages(int stageCount, int expected)
    {
        byte[] report = Status((StageCountIndex, stageCount));

        KeychronProtocol.DecodeStatus(report, KeychronProtocol.Models[M6], null).DpiStages.Should().HaveCount(expected);
    }

    [Theory]
    [InlineData(0x10, 0, 500)]
    [InlineData(0x12, 2, 500)]
    [InlineData(0x01, 1, 125)]
    [InlineData(0x52, 2, 8000)]
    public void DecodeStatus_UsbLevels_PicksStageInsideTheCountAndRateOfTheGear(int levels, int expectedStage, int expectedHz)
    {
        MouseStatus status = KeychronProtocol.DecodeStatus(Status((LevelsUsbIndex, levels)), KeychronProtocol.Models[M6], null);

        (status.ActiveDpiStage, status.PollingRateHz).Should().Be((expectedStage, expectedHz));
    }

    [Theory]
    [InlineData(LevelsUsbIndex, 0x60)]
    [InlineData(LevelsUsbIndex, 0x15)]
    [InlineData(FirstGearIndex + 1, 6)]
    [InlineData(StageCountIndex, 0)]
    [InlineData(StageCountIndex, 6)]
    [InlineData(PollingCountIndex, 0)]
    [InlineData(PollingCountIndex, 7)]
    public void DecodeStatus_MalformedCountIndexOrGear_ThrowsInvalidData(int index, int value)
    {
        byte[] report = Status((index, value));

        Action act = () => KeychronProtocol.DecodeStatus(report, KeychronProtocol.Models[M6], null);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(0xE4, 100, true)]
    [InlineData(0x32, 50, false)]
    [InlineData(0x80, 0, true)]
    [InlineData(0x65, null, false)]
    [InlineData(0xFF, null, true)]
    public void DecodeStatus_BatteryByte_IsPercentAndChargingBit(int value, int? percent, bool charging)
    {
        KeychronProtocol.DecodeStatus(Status((BatteryIndex, value)), KeychronProtocol.Models[M6], null).Battery
            .Should().Be(new BatteryStatus(percent, charging));
    }

    [Theory]
    [InlineData("B40406312E302E3300", "1.0.3")]
    [InlineData("B404052031FF2E3200", "1.2")]
    [InlineData("B40400312E30", null)]
    public void DecodeFirmware_LengthPrefixedAscii_KeepsPrintableText(string prefixHex, string? expected)
    {
        KeychronProtocol.DecodeFirmware(Padded(prefixHex)).Should().Be(expected);
    }

    [Fact]
    public async Task ReadStatusAsync_M6_DecodesStatusAndFirmware()
    {
        using FakeReportTransport transport = new();
        transport.Answer(StatusRequest, FirmwareReply, StatusReply);
        transport.Answer(FirmwareRequest, FirmwareReply);
        using KeychronDriver driver = new(transport, KeychronProtocol.Models[M6]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.0.3",
            new BatteryStatus(100, IsCharging: true),
            [new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(1600, 1600)],
            ActiveDpiStage: 0,
            PollingRateHz: 500,
            new MouseLimits(100, 26000, 50, AllRates),
            []));
        transport.Sent.Select(Convert.ToHexString).Should().Equal(StatusRequest, FirmwareRequest);
    }

    [Fact]
    public async Task ReadStatusAsync_NoFirmwareReply_HasNoFirmware()
    {
        using FakeReportTransport transport = new();
        transport.Answer(StatusRequest, StatusReply);
        using KeychronDriver driver = new(transport, KeychronProtocol.Models[M6]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status?.Firmware.Should().BeNull();
        status.Should().NotBeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRequest()
    {
        using FakeReportTransport transport = new();
        using KeychronDriver driver = new(transport, KeychronProtocol.Models[M6]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadReceiverAsync_CabledMouse_IsNullWithoutSending()
    {
        using FakeReportTransport transport = new();
        using KeychronDriver driver = new(transport, KeychronProtocol.Models[M6]);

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
        using KeychronDriver driver = new(transport, KeychronProtocol.Models[M6]);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0xD060)]
    public void Create_ModelWithItsFfc1Collection_OpensOnlyThatCollection(int productId)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new KeychronFamily().Create(
            Detected((ushort)KeychronVendorId, (ushort)productId, DeviceKind.Mouse, KeychronProtocol.UsagePage, 64), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<KeychronDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(KeychronProtocol.UsagePage);
    }

    [Theory]
    [InlineData(KeychronVendorId, KeychronKeyboard, DeviceKind.Keyboard, 0xFFC1, 64)]
    [InlineData(KeychronVendorId, KeychronKeyboard, DeviceKind.Mouse, 0xFFC1, 64)]
    [InlineData(KeychronVendorId, M6, DeviceKind.Keyboard, 0xFFC1, 64)]
    [InlineData(KeychronVendorId, 0xD029, DeviceKind.Mouse, 0xFFC1, 64)]
    [InlineData(KeychronVendorId, 0xD0A3, DeviceKind.Mouse, 0xFFC1, 64)]
    [InlineData(KeychronVendorId, 0x0440, DeviceKind.Mouse, 0xFF60, 33)]
    [InlineData(KeychronVendorId, M6, DeviceKind.Mouse, 0xFF60, 33)]
    [InlineData(KeychronVendorId, M6, DeviceKind.Mouse, 0x008C, 64)]
    [InlineData(KeychronVendorId, M6, DeviceKind.Mouse, 0xFFC1, 21)]
    [InlineData(0x361D, M6, DeviceKind.Mouse, 0xFFC1, 64)]
    public void Create_KeyboardReceiverOtherCollectionOrVendor_IsNull(int vendorId, int productId, DeviceKind kind, int usagePage, int outputLength)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new KeychronFamily().Create(
            Detected((ushort)vendorId, (ushort)productId, kind, (ushort)usagePage, outputLength), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void MouseDrivers_KeychronKeyboardWithAnFfc1Collection_IsNotClaimed()
    {
        RecordingOpener opener = new();
        DetectedDevice keyboard = DeviceDetector.Detect(
        [
            new HidInterfaceInfo(@"\\?\hid#kbd", (ushort)KeychronVendorId, (ushort)KeychronKeyboard, 0, 0x01, 0x06, "Keychron HE keyboard"),
            new HidInterfaceInfo(@"\\?\hid#col02", (ushort)KeychronVendorId, (ushort)KeychronKeyboard, 1, KeychronProtocol.UsagePage, 0x01, "Keychron HE keyboard", 0, 0, 64, 64),
        ]).Single();

        using IMouseDriver? driver = MouseDrivers.Create(keyboard, opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryKeychronId_IsAReadOnlyCabledMouseFromTheModelTable()
    {
        KnownDevice[] keychron = [.. DeviceCatalog.All.Where(device => device.VendorId == KeychronVendorId)];

        keychron.Select(device => device.ProductId).Should().BeEquivalentTo(KeychronProtocol.Models.Keys);
        keychron.Should().AllSatisfy(device =>
        {
            (device.Kind, device.Connection).Should().Be((DeviceKind.Mouse, DeviceCatalog.WiredConnection));
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated);
        });
    }

    [Theory]
    [InlineData(KeychronKeyboard)]
    [InlineData(0x0440)]
    [InlineData(0xD026)]
    [InlineData(0xD029)]
    public void Catalog_KeychronKeyboardNapeOrLinkReceiver_IsAbsent(int productId)
    {
        DeviceCatalog.Find((ushort)KeychronVendorId, (ushort)productId).Should().BeNull();
    }

    private static byte[] Padded(string prefixHex)
    {
        byte[] report = new byte[KeychronProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);
        return report;
    }

    private static byte[] Status((int Index, int Value) change)
    {
        byte[] report = Convert.FromHexString(StatusReply);
        report[change.Index] = (byte)change.Value;
        return report;
    }

    private static DetectedDevice Detected(ushort vendorId, ushort productId, DeviceKind kind, ushort usagePage, int outputLength) =>
        new(vendorId, productId, "Keychron", kind, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#col02", vendorId, productId, 1, usagePage, 0x01, "Keychron", 0, 0, 64, outputLength)]);
}
