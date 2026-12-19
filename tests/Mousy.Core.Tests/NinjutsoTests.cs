using Mousy.Core;
using Mousy.Core.Protocols.Ninjutso;

namespace Mousy.Core.Tests;

// Replies from OpenMouse src/drivers/ninjutso/hid.test.ts lines 188-303: a Sora V2 on its cable (1915:ae11, 704-byte
// settings) and the 8K receiver 1915:ae8c (74-byte settings, replies "as the receiver sends them").
public sealed class NinjutsoTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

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
    public void BuildProfileRequest_IsReport5Command13WithItsFixedHead()
    {
        Convert.ToHexString(NinjutsoProtocol.BuildProfileRequest()).Should().Be("050D00000100" + "0016" + new string('0', 48));
    }

    [Fact]
    public void BuildSettingsRequest_Profile1Compact_IsReport4Command38PaddedTo74Bytes()
    {
        byte[] report = NinjutsoProtocol.BuildSettingsRequest(1, NinjutsoProtocol.CompactSettingsLength);

        Convert.ToHexString(report).Should().Be("042600000100" + "01" + new string('0', 134));
    }

    [Fact]
    public void Settings8KReceiver_DecodesStagesPollingBatteryAndMotionSync()
    {
        byte[] settings = ReceiverSettings();

        NinjutsoProtocol.IsValidSettings(settings, NinjutsoProtocol.CompactSettingsLength).Should().BeTrue();
        NinjutsoProtocol.DecodeStages(settings).Should().Equal(new DpiStage(1600, 1600));
        NinjutsoProtocol.DecodeActiveStage(settings).Should().Be(0);
        NinjutsoProtocol.DecodePollingRate(settings, isFastReceiver: true).Should().Be(8000);
        NinjutsoProtocol.DecodeBattery(settings, isReceiver: true).Should().Be(new BatteryStatus(64, IsCharging: false));
        NinjutsoProtocol.DecodeMotionSync(settings).Should().Be(new SettingStatus(DeviceFeature.MotionSync, 0, [0, 1]));
    }

    [Theory]
    [InlineData(5, 0x01)]
    [InlineData(1, 0x00)]
    [InlineData(73, 0xFF)]
    public void IsValidSettings_ChangedByteOrNoEcho_IsFalse(int offset, byte value)
    {
        byte[] settings = ReceiverSettings();
        settings[offset] = value;

        NinjutsoProtocol.IsValidSettings(settings, NinjutsoProtocol.CompactSettingsLength).Should().BeFalse();
    }

    [Fact]
    public void IsValidSettings_AllZeroReply_IsFalse()
    {
        NinjutsoProtocol.IsValidSettings(new byte[NinjutsoProtocol.CompactSettingsLength], NinjutsoProtocol.CompactSettingsLength).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, false, 1000)]
    [InlineData(3, false, 1000)]
    [InlineData(1, true, 2000)]
    [InlineData(4, true, 1000)]
    public void DecodePollingRate_CodeAndReceiver_IsItsRate(byte code, bool isFastReceiver, int expected)
    {
        byte[] settings = ReceiverSettings();
        settings[9 + 24] = code;

        NinjutsoProtocol.DecodePollingRate(settings, isFastReceiver).Should().Be(expected);
    }

    [Fact]
    public void DecodeStages_FourStagesActiveThird_ReadsEachStage()
    {
        byte[] settings = Settings(NinjutsoProtocol.FullSettingsLength, (7, 87), (11, 4), (12, 31), (14, 15), (16, 63), (18, 0x57), (19, 0x02), (20, 2));

        NinjutsoProtocol.DecodeStages(settings).Should().Equal(new DpiStage(1600, 1600), new DpiStage(800, 800), new DpiStage(3200, 3200), new DpiStage(30000, 30000));
        NinjutsoProtocol.DecodeActiveStage(settings).Should().Be(2);
    }

    [Theory]
    [InlineData(101, null)]
    [InlineData(100, 100)]
    public void DecodeBattery_Percent_IsNullAbove100(byte percent, int? expected)
    {
        byte[] settings = ReceiverSettings();
        settings[9 + 7] = percent;

        NinjutsoProtocol.DecodeBattery(settings, isReceiver: false).Should().Be(new BatteryStatus(expected, IsCharging: true));
    }

    [Theory]
    [InlineData("050900000100000000" + "040111AE", "AE110104")]
    [InlineData("050D00000100000000" + "040111AE", null)]
    [InlineData("050900000100000000" + "04011100", null)]
    [InlineData("0509000001", null)]
    public void DecodeFirmware_EchoedReplyWithMarker_IsFourBytesMostSignificantFirst(string hex, string? expected)
    {
        NinjutsoProtocol.DecodeFirmware(Convert.FromHexString(hex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("0528000001000000" + "0011AE", (ushort)0xAE11)]
    [InlineData("0528000001000000" + "000000", null)]
    [InlineData("0509000001000000" + "0011AE", null)]
    public void DecodePairedProductId_EchoedReply_IsLittleEndianIdOrNull(string hex, ushort? expected)
    {
        NinjutsoProtocol.DecodePairedProductId(Convert.FromHexString(hex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("050D0000010000160000", CommandKind.Read)]
    [InlineData("05090000010000000000", CommandKind.Read)]
    [InlineData("05090000010000040000", CommandKind.Read)]
    [InlineData("05280000010000020000", CommandKind.Read)]
    [InlineData("05090000010000010000", CommandKind.Forbidden)]
    [InlineData("050500000100001600", CommandKind.Forbidden)]
    [InlineData("050600000100001601", CommandKind.Forbidden)]
    [InlineData("050A00000100001601", CommandKind.Forbidden)]
    [InlineData("050B00000100001601", CommandKind.Forbidden)]
    [InlineData("050E00000100001601", CommandKind.Forbidden)]
    [InlineData("051700000100001601", CommandKind.Forbidden)]
    [InlineData("052400000100000101", CommandKind.Forbidden)]
    [InlineData("050C00000100001601", CommandKind.Forbidden)]
    [InlineData("051900000100001601", CommandKind.Forbidden)]
    [InlineData("052900000100", CommandKind.Forbidden)]
    [InlineData("052D00000100001601", CommandKind.Forbidden)]
    [InlineData("050100000300001600", CommandKind.Forbidden)]
    [InlineData("050D000001000016000001", CommandKind.Forbidden)]
    public void CommandPolicy_Report5_OnlyListedReadsPassByteForByte(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[NinjutsoProtocol.CommandLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new NinjutsoCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Theory]
    [InlineData(74, "04260000010001", CommandKind.Read)]
    [InlineData(704, "04260000010003", CommandKind.Read)]
    [InlineData(74, "04260000010000", CommandKind.Forbidden)]
    [InlineData(75, "04260000010001", CommandKind.Forbidden)]
    [InlineData(74, "04070000010040", CommandKind.Forbidden)]
    [InlineData(704, "0407000001015C02", CommandKind.Forbidden)]
    [InlineData(74, "04100000000100", CommandKind.Forbidden)]
    [InlineData(74, "0426000001000101", CommandKind.Forbidden)]
    public void CommandPolicy_Report4_OnlyTheSettingsReadPasses(int length, string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[length];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new NinjutsoCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public async Task ReadStatusAsync_8KReceiverReplies_DecodesEveryField()
    {
        using FakeHidTransport transport = new();
        transport.Reply(ProfileReply(), ReceiverSettings(), Reply("050900000100000000" + "040111AE"));
        using NinjutsoDriver driver = new(transport, isReceiver: true, isFastReceiver: true, NinjutsoProtocol.CompactSettingsLength, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "AE110104",
            new BatteryStatus(64, IsCharging: false),
            [new DpiStage(1600, 1600)],
            ActiveDpiStage: 0,
            PollingRateHz: 8000,
            new MouseLimits(50, 30000, 50, [1000, 2000, 4000, 8000]),
            [new(DeviceFeature.MotionSync, 0, [0, 1])]));
        transport.Sent.Select(report => Convert.ToHexString(report[..2])).Should().Equal("050D", "0426", "0509");
        transport.Sent[2][7].Should().Be(NinjutsoProtocol.RelayedMouse);
    }

    [Fact]
    public async Task ReadStatusAsync_MouseOnCable_ReadsFullSettingsAndLocalFirmware()
    {
        using FakeHidTransport transport = new();
        transport.Reply(
            ProfileReply(),
            Settings(NinjutsoProtocol.FullSettingsLength, (7, 87), (11, 4), (12, 31), (22, 1), (23, 1)),
            Reply("050900000100000000" + "030F01AE"));
        using NinjutsoDriver driver = new(transport, isReceiver: false, isFastReceiver: false, NinjutsoProtocol.FullSettingsLength, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status!.Firmware.Should().Be("AE010F03");
        status.Battery.Should().Be(new BatteryStatus(87, IsCharging: true));
        status.PollingRateHz.Should().Be(1000);
        status.Settings.Should().Equal(new SettingStatus(DeviceFeature.MotionSync, 1, [0, 1]));
        transport.Sent[1].Should().HaveCount(NinjutsoProtocol.FullSettingsLength);
        transport.Sent[2][7].Should().Be(NinjutsoProtocol.LocalDevice);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterThreeAttempts()
    {
        using FakeHidTransport transport = new();
        using NinjutsoDriver driver = new(transport, isReceiver: true, isFastReceiver: true, NinjutsoProtocol.CompactSettingsLength, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadReceiverAsync_Receiver_ReportsFirmwareAndPairedMouse()
    {
        using FakeHidTransport transport = new();
        transport.Reply(Reply("050900000100000000" + "040111AE"), Reply("052800000100000000" + "11AE"));
        using NinjutsoDriver driver = new(transport, isReceiver: true, isFastReceiver: true, NinjutsoProtocol.CompactSettingsLength, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().Be(new ReceiverStatus("AE110104", 0xAE11, []));
        transport.Sent[0][7].Should().Be(NinjutsoProtocol.LocalDevice);
    }

    [Fact]
    public async Task ReadReceiverAsync_MouseOnCable_IsNullWithoutSending()
    {
        using FakeHidTransport transport = new();
        using NinjutsoDriver driver = new(transport, isReceiver: false, isFastReceiver: false, NinjutsoProtocol.FullSettingsLength, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().BeNull();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRejectedWithoutSending(string method, Func<IMouseDriver, Func<Task>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        using FakeHidTransport transport = new();
        using NinjutsoDriver driver = new(transport, isReceiver: true, isFastReceiver: true, NinjutsoProtocol.CompactSettingsLength, NoDelay);

        await call(driver).Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0xFFA0, 74, true)]
    [InlineData(0xFF00, 704, true)]
    [InlineData(0xFFA0, 32, false)]
    [InlineData(0x00FF, 704, false)]
    [InlineData(0x0001, 704, false)]
    public void IsConfigInterface_VendorPageAndLength_MatchOnlyTheConfigCollection(int usagePage, int featureLength, bool expected)
    {
        HidInterfaceInfo collection = new("path", 0x1915, 0xAE8C, 2, (ushort)usagePage, 1, "Ninjutso Sora V2 8K", featureLength);

        NinjutsoDriver.IsConfigInterface(collection).Should().Be(expected);
    }

    [Fact]
    public void Catalog_EveryNinjutsoId_IsReadOnlyWithMacrosBlocked()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x1915).Should().HaveCount(3).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature =>
                feature.Feature == DeviceFeature.Macros ? feature.State == FeatureState.Blocked : feature.State == FeatureState.NotValidated));
    }

    private static byte[] ProfileReply() => Reply("050D00000100000000" + "01");

    // A report-5 reply as the receiver sends it: report id, echoed command, padded to 32 bytes.
    private static byte[] Reply(string hex)
    {
        byte[] reply = new byte[NinjutsoProtocol.CommandLength];
        Hex(hex).CopyTo(reply, 0);
        return reply;
    }

    private static byte[] ReceiverSettings() => Settings(NinjutsoProtocol.CompactSettingsLength, (7, 64), (11, 1), (12, 31), (24, 3));

    // A settings reply: report id, echoed command 38, profile 1, data from byte 9, checksum in the last two bytes.
    private static byte[] Settings(int length, params (int Offset, byte Value)[] data)
    {
        byte[] settings = new byte[length];
        Hex("042600000100" + "01").CopyTo(settings, 0);
        foreach ((int offset, byte value) in data)
        {
            settings[9 + offset] = value;
        }

        int sum = settings.Take(length - 3).Sum(value => value);
        settings[length - 2] = (byte)(sum & 0xFF);
        settings[length - 1] = (byte)(sum >> 8);
        return settings;
    }

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
