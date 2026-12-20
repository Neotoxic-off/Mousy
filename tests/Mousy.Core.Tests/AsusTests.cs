using Mousy.Core;
using Mousy.Core.Protocols.Asus;

namespace Mousy.Core.Tests;

// Reply layouts from OpenMouse src/asus/index.ts lines 348-483 (commit 69cc6b9) and libratbag src/asus.c lines 236-416,
// with the report id 0 Windows keeps at byte 0. No capture of a real ASUS mouse exists.
public sealed class AsusTests
{
    private const ushort GladiusII = 0x1845;
    private const ushort HarpeAceMini = 0x1B63;
    private const string GladiusSettings = "120400000F001F00030002000100";
    private const string GladiusProfile = "120000000000000000000002";

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.Debounce, 12, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800, 1600], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Fact]
    public void BuildRequest_SettingsRead_IsReportIdZeroThenCommandPaddedTo65Bytes()
    {
        Convert.ToHexString(AsusProtocol.BuildRequest(AsusProtocol.Settings)).Should().Be(Report("120400"));
    }

    [Theory]
    [InlineData("00120400", CommandKind.Read)]
    [InlineData("00120402", CommandKind.Read)]
    [InlineData("00120000", CommandKind.Read)]
    [InlineData("00120700", CommandKind.Read)]
    [InlineData("00120401", CommandKind.Forbidden)]
    [InlineData("00120403", CommandKind.Forbidden)]
    [InlineData("0012040001", CommandKind.Forbidden)]
    [InlineData("03120400", CommandKind.Forbidden)]
    [InlineData("0051310000", CommandKind.Forbidden)]
    [InlineData("00512800", CommandKind.Forbidden)]
    [InlineData("00513501", CommandKind.Forbidden)]
    [InlineData("00500200", CommandKind.Forbidden)]
    [InlineData("00500300", CommandKind.Forbidden)]
    [InlineData("00500400", CommandKind.Forbidden)]
    [InlineData("00513600", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedPayloadFreeReadsPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[AsusProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new AsusCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new AsusCommandPolicy().Classify(Convert.FromHexString("00120400")).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_GladiusII_DecodesTwoStagesRateDebounceAndSnapping()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Report("120400"), Report(GladiusSettings));
        transport.Answer(Report("120000"), Report(GladiusProfile));
        using AsusDriver driver = new(transport, Model(GladiusII));

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            null,
            new BatteryStatus(null, IsCharging: false),
            [new DpiStage(1600, 1600), new DpiStage(3200, 3200)],
            ActiveDpiStage: 1,
            PollingRateHz: 1000,
            new MouseLimits(100, 12_000, 100, [125, 250, 500, 1000]),
            [new(DeviceFeature.Debounce, 12, AsusProtocol.DebounceChoices), new(DeviceFeature.AngleSnapping, 1, [0, 1])]));
        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReadStatusAsync_HarpeAceMini_DecodesXyDpiBatterySleepAndFirmware()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Report("120400"), Report("12040000" + "0000000000000000" + "030000000000"));
        transport.Answer(Report("120402"), Report("12040200" + "0F001F00" + "1F001F00" + "3F003F00" + "7F007F00"));
        transport.Answer(Report("120000"), Report("120000" + "00000000000000" + "0003" + "0000" + "150001"));
        transport.Answer(Report("120700"), Report("12070000" + "32" + "03" + "00" + "0000" + "01"));
        using AsusDriver driver = new(transport, Model(HarpeAceMini));

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.00.15",
            new BatteryStatus(50, IsCharging: true),
            [new DpiStage(800, 1600), new DpiStage(1600, 1600), new DpiStage(3200, 3200), new DpiStage(6400, 6400)],
            ActiveDpiStage: 2,
            PollingRateHz: 1000,
            new MouseLimits(50, 42_000, 50, [125, 250, 500, 1000]),
            [new(DeviceFeature.AngleSnapping, 0, [0, 1]), new(DeviceFeature.SleepTimeout, 300, AsusProtocol.SleepChoices)]));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("FFAA")]
    public async Task ReadStatusAsync_SilentOrAsleepMouse_IsNullAfterOneRequest(string? replyHex)
    {
        using FakeReportTransport transport = new();
        if (replyHex is not null)
        {
            transport.Answer(Report("120400"), Report(replyHex));
        }

        using AsusDriver driver = new(transport, Model(GladiusII));

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadStatusAsync_NoProfileReply_ThrowsDeviceNotResponding()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Report("120400"), Report(GladiusSettings));
        using AsusDriver driver = new(transport, Model(GladiusII));

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Theory]
    [InlineData("120400000F001F00070002000100", GladiusProfile)]
    [InlineData(GladiusSettings, "120000000000000000000003")]
    [InlineData(GladiusSettings, "120000000000000000000000")]
    public async Task ReadStatusAsync_UnknownPollingCodeOrStage_ThrowsInvalidData(string settingsHex, string profileHex)
    {
        ArgumentNullException.ThrowIfNull(settingsHex);
        ArgumentNullException.ThrowIfNull(profileHex);
        using FakeReportTransport transport = new();
        transport.Answer(Report("120400"), Report(settingsHex));
        transport.Answer(Report("120000"), Report(profileHex));
        using AsusDriver driver = new(transport, Model(GladiusII));

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>();
    }

    [Theory]
    [InlineData(0, null)]
    [InlineData(1, 1)]
    [InlineData(100, 100)]
    [InlineData(101, null)]
    public void DecodeBattery_Percent_IsUnknownWhenZeroOrAboveHundred(int percent, int? expected)
    {
        byte[] power = new byte[64];
        power[4] = (byte)percent;

        AsusProtocol.DecodeBattery(power).Should().Be(new BatteryStatus(expected, IsCharging: false));
    }

    [Theory]
    [InlineData("150001", "1.00.15")]
    [InlineData("000000", null)]
    [InlineData("FF0001", null)]
    [InlineData("1A0001", null)]
    public void DecodeFirmware_ProfileBytes14To16_IsBcdVersionOrNull(string bytesHex, string? expected)
    {
        byte[] profile = new byte[64];
        Convert.FromHexString(bytesHex).CopyTo(profile, 14);

        AsusProtocol.DecodeFirmware(profile).Should().Be(expected);
    }

    [Theory]
    [InlineData(0x00, 60)]
    [InlineData(0x04, 600)]
    [InlineData(0xFF, 0)]
    public void DecodeSettings_SleepCode_IsItsSeconds(int code, int expected)
    {
        byte[] power = new byte[64];
        power[5] = (byte)code;

        IReadOnlyList<SettingStatus> settings = AsusProtocol.DecodeSettings(Model(HarpeAceMini), new byte[64], power);

        settings.Should().ContainSingle(setting => setting.Feature == DeviceFeature.SleepTimeout).Which.Value.Should().Be(expected);
    }

    [Theory]
    [InlineData(0x05)]
    [InlineData(0xFE)]
    public void DecodeSettings_UnknownSleepCode_IsLeftOut(int code)
    {
        byte[] power = new byte[64];
        power[5] = (byte)code;

        AsusProtocol.DecodeSettings(Model(HarpeAceMini), new byte[64], power).Should().NotContain(setting => setting.Feature == DeviceFeature.SleepTimeout);
    }

    [Fact]
    public async Task ReadReceiverAsync_AnyModel_IsNullWithoutSending()
    {
        using FakeReportTransport transport = new();
        using AsusDriver driver = new(transport, Model(GladiusII));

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
        using AsusDriver driver = new(transport, Model(GladiusII));

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_KnownMouseWithItsVendorCollection_OpensOnlyThatCollection()
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new AsusFamily().Create(Detected(GladiusII, 0xFF01, AsusProtocol.ReportLength), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<AsusDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(0xFF01);
    }

    [Theory]
    [InlineData(0x1ACE, 0xFF01, 65)]
    [InlineData(0x1B65, 0xFF01, 65)]
    [InlineData(0x1898, 0xFF01, 65)]
    [InlineData(0x1845, 0x0001, 65)]
    [InlineData(0x1845, 0xFF01, 64)]
    public void Create_UnlistedIdOrNoConfigCollection_IsNull(int productId, int usagePage, int reportLength)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new AsusFamily().Create(Detected((ushort)productId, (ushort)usagePage, reportLength), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryAsusId_IsReadOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x0B05).Should().HaveCount(2).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated));
    }

    private static AsusModel Model(ushort productId) =>
        DeviceCatalog.AsusModelOf(productId) ?? throw new ArgumentOutOfRangeException(nameof(productId), productId, "Not an ASUS catalog id.");

    // Report id 0, then the 64-byte payload zero padded.
    private static string Report(string payloadHex) => "00" + payloadHex.PadRight(128, '0');

    private static DetectedDevice Detected(ushort productId, ushort usagePage, int reportLength) =>
        new(0x0B05, productId, "ASUS", DeviceKind.Mouse, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#mi_01", 0x0B05, productId, 1, usagePage, 0x01, "ASUS", 0, 0, reportLength, reportLength)]);
}
