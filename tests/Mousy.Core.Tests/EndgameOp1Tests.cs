using Mousy.Core;
using Mousy.Core.Protocols.EndgameGear;

namespace Mousy.Core.Tests;

// Config block from a cabled OP1w 4K v2 (firmware V1.07) diagnostics report, same layout as the 8K v2:
// OpenMouse src/drivers/endgame/egg-op1-hid.test.ts lines 10-20 (1000 Hz, lift-off 1.7 mm, one 1600 DPI stage).
public sealed class EndgameOp1Tests
{
    private const string ReportedBlob =
        "0000000301082100010A0000000001FF" +
        "FF0001010000FF0102FF0000010300FF" +
        "00010400400640060020032003004006" +
        "400600800C800C000100000000F00002" +
        "00000000F00004000000000800100000" +
        "0000080008000000000809F100000000" +
        "080101000000000801FF0000000008";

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
    public void BuildCommand_LoadConfig_IsReportA1ThenOperationZeroPaddedTo64Bytes()
    {
        byte[] report = EndgameOp1Protocol.BuildCommand(EndgameOp1Protocol.LoadConfig);

        Convert.ToHexString(report).Should().Be("A112" + new string('0', 124));
    }

    [Fact]
    public void IsValidConfig_ReportedBlob_DecodesStagesPollingLiftOffAndMotionSync()
    {
        byte[] config = Config(ReportedBlob);

        EndgameOp1Protocol.IsValidConfig(config).Should().BeTrue();
        EndgameOp1Protocol.DecodeStages(config).Should().Equal(new DpiStage(1600, 1600));
        EndgameOp1Protocol.DecodePollingRate(config).Should().Be(1000);
        EndgameOp1Protocol.DecodeSettings(config).Should().Equal(
            new SettingStatus(DeviceFeature.LiftOffDistance, 17, [7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17]),
            new SettingStatus(DeviceFeature.MotionSync, 0, [0, 1]));
    }

    [Theory]
    [InlineData(1, 0x03)]
    [InlineData(1, 0x07)]
    [InlineData(30, 0x00)]
    [InlineData(30, 0x05)]
    [InlineData(21, 0x00)]
    [InlineData(21, 0x03)]
    [InlineData(53, 0x80)]
    public void IsValidConfig_BusyStatusOrOutOfRangeField_IsFalse(int offset, byte value)
    {
        byte[] config = Config(ReportedBlob);
        config[offset] = value;

        EndgameOp1Protocol.IsValidConfig(config).Should().BeFalse();
    }

    [Fact]
    public void IsValidConfig_ShortReply_IsFalse()
    {
        EndgameOp1Protocol.IsValidConfig(Config(ReportedBlob)[..130]).Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0, 7)]
    [InlineData(4, 0, 11)]
    [InlineData(10, 0, 17)]
    [InlineData(0, 1, 10)]
    [InlineData(1, 1, 20)]
    public void DecodeSettings_IndexAndGlassMode_IsItsTenthsOfAMillimetre(byte index, byte glassMode, int expected)
    {
        byte[] config = Config(ReportedBlob);
        config[25] = index;
        config[127] = glassMode;

        EndgameOp1Protocol.DecodeSettings(config)[0].Value.Should().Be(expected);
    }

    [Theory]
    [InlineData(11, 0)]
    [InlineData(2, 1)]
    public void DecodeSettings_LiftOffIndexOutsideItsList_IsLeftOut(byte index, byte glassMode)
    {
        byte[] config = Config(ReportedBlob);
        config[25] = index;
        config[127] = glassMode;

        EndgameOp1Protocol.DecodeSettings(config).Select(setting => setting.Feature).Should().Equal(DeviceFeature.MotionSync);
    }

    [Fact]
    public void DecodeStages_SplitStage_KeepsXAndY()
    {
        byte[] config = Config(ReportedBlob);
        config[30] = 2;
        Convert.FromHexString("01" + "2003" + "4006").CopyTo(config, 56);

        EndgameOp1Protocol.DecodeStages(config).Should().Equal(new DpiStage(1600, 1600), new DpiStage(800, 1600));
    }

    [Theory]
    [InlineData("0137", "1.37")]
    [InlineData("0107", "1.07")]
    public void DecodeFirmware_OkReplyWithBcdBytes_IsMajorDotPatch(string statusAndPatch, string expected)
    {
        byte[] reply = new byte[EndgameOp1Protocol.CommandLength];
        reply[1] = Convert.FromHexString(statusAndPatch)[0];
        reply[17] = Convert.FromHexString(statusAndPatch)[1];
        reply[18] = 0x01;

        EndgameOp1Protocol.DecodeFirmware(reply).Should().Be(expected);
    }

    [Theory]
    [InlineData(0x03, 0x37, 0x01)]
    [InlineData(0x01, 0x00, 0x00)]
    [InlineData(0x01, 0x3A, 0x01)]
    public void DecodeFirmware_BusyZeroOrNonBcdReply_IsNull(byte status, byte patch, byte major)
    {
        byte[] reply = new byte[EndgameOp1Protocol.CommandLength];
        reply[1] = status;
        reply[17] = patch;
        reply[18] = major;

        EndgameOp1Protocol.DecodeFirmware(reply).Should().BeNull();
    }

    [Theory]
    [InlineData("A102", CommandKind.Read)]
    [InlineData("A112", CommandKind.Read)]
    [InlineData("A111", CommandKind.Forbidden)]
    [InlineData("A113", CommandKind.Forbidden)]
    [InlineData("A114", CommandKind.Forbidden)]
    [InlineData("A115", CommandKind.Forbidden)]
    [InlineData("A116", CommandKind.Forbidden)]
    [InlineData("A170", CommandKind.Forbidden)]
    [InlineData("A10E", CommandKind.Forbidden)]
    [InlineData("A0110F", CommandKind.Forbidden)]
    [InlineData("A1120F", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedReadsWithoutArgumentsPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[EndgameOp1Protocol.CommandLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new EndgameOp1CommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_ConfigSizedStore_IsForbidden()
    {
        byte[] store = new byte[EndgameOp1Protocol.ConfigLength];
        store[0] = EndgameOp1Protocol.ConfigReportId;
        store[1] = 0x11;

        new EndgameOp1CommandPolicy().Classify(store).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_ConfigAndFirmwareReplies_DecodesEveryField()
    {
        using FakeHidTransport transport = new();
        transport.Reply(Config(ReportedBlob), FirmwareReply());
        using EndgameOp1Driver driver = new(transport, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.07",
            new BatteryStatus(null, false),
            [new DpiStage(1600, 1600)],
            ActiveDpiStage: 0,
            PollingRateHz: 1000,
            new MouseLimits(10, 30000, 10, [125, 250, 500, 1000, 2000, 4000, 8000]),
            [new(DeviceFeature.LiftOffDistance, 17, [7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17]), new(DeviceFeature.MotionSync, 0, [0, 1])]));
        transport.Sent.Select(report => Convert.ToHexString(report[..2])).Should().Equal("A112", "A102");
    }

    [Fact]
    public async Task ReadStatusAsync_BusyThenConfig_RetriesTheLoad()
    {
        byte[] busy = new byte[EndgameOp1Protocol.ConfigLength];
        busy[1] = 0x03;
        using FakeHidTransport transport = new();
        transport.Reply(busy, Config(ReportedBlob), FirmwareReply());
        using EndgameOp1Driver driver = new(transport, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status!.PollingRateHz.Should().Be(1000);
        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterThreeAttempts()
    {
        using FakeHidTransport transport = new();
        using EndgameOp1Driver driver = new(transport, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadReceiverAsync_WiredMouse_IsNullWithoutSending()
    {
        using FakeHidTransport transport = new();
        using EndgameOp1Driver driver = new(transport, NoDelay);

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
        using EndgameOp1Driver driver = new(transport, NoDelay);

        await call(driver).Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0xFF01, 0x02, 1041, true)]
    [InlineData(0xFF01, 0x02, 64, false)]
    [InlineData(0xFF02, 0x02, 1041, false)]
    [InlineData(0x0001, 0x02, 1041, false)]
    public void IsConfigInterface_UsagePageUsageAndLength_MatchOnlyTheConfigCollection(int usagePage, int usage, int featureLength, bool expected)
    {
        HidInterfaceInfo collection = new("path", 0x3367, 0x1978, 1, (ushort)usagePage, (ushort)usage, "OP1 8K v2", featureLength);

        EndgameOp1Driver.IsConfigInterface(collection).Should().Be(expected);
    }

    [Fact]
    public void Catalog_Op18KV2_IsReadOnlyMouse()
    {
        KnownDevice? device = DeviceCatalog.Find(0x3367, 0x1978);

        device!.Kind.Should().Be(DeviceKind.Mouse);
        device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated);
    }

    private static byte[] Config(string blobHex)
    {
        byte[] config = new byte[EndgameOp1Protocol.ConfigLength];
        config[0] = EndgameOp1Protocol.CommandReportId;
        config[1] = 0x01;
        Convert.FromHexString(blobHex).CopyTo(config, 16);
        return config;
    }

    private static byte[] FirmwareReply()
    {
        byte[] reply = new byte[EndgameOp1Protocol.CommandLength];
        reply[0] = EndgameOp1Protocol.CommandReportId;
        reply[1] = 0x01;
        reply[17] = 0x07;
        reply[18] = 0x01;
        return reply;
    }
}
