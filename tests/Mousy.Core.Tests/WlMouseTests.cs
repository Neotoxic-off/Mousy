using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

// Vectors from docs/protocols/wlmouse.md section 6.
public sealed class WlMouseTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    [Fact]
    public void BuildRequest_BatteryRead_IsReportIdThenSpecVector1ZeroPaddedTo65Bytes()
    {
        byte[] report = WlMouseProtocol.BuildRequest(WlMouseProtocol.ReadBattery, []);

        report.Should().HaveCount(65);
        Convert.ToHexString(report).Should().Be("00" + "000002020083" + new string('0', 116));
    }

    [Fact]
    public void BuildRequest_DpiStagesReadForProfile2_MatchesSpecVector16()
    {
        byte[] report = WlMouseProtocol.BuildRequest(WlMouseProtocol.ReadDpiStages, [0x02, 0x06]);

        Convert.ToHexString(report[1..9]).Should().Be("0000020A01810206");
    }

    [Fact]
    public void BuildRequest_ArgumentsLongerThanFrame_Throws()
    {
        Action act = () => WlMouseProtocol.BuildRequest(WlMouseProtocol.ReadBattery, new byte[59]);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("00" + "A10002020083" + "0164")]
    [InlineData("00" + "00A10002020083" + "0164")]
    public void ParseReply_BatteryAtOffsetZeroOrOne_DecodesChargingFull(string hex)
    {
        Reply? reply = WlMouseProtocol.ParseReply(Convert.FromHexString(hex), WlMouseProtocol.ReadBattery);

        reply.Should().NotBeNull();
        reply!.Status.Should().Be(ReplyStatus.Ok);
        WlMouseProtocol.DecodeBattery(reply.Payload).Should().Be(new BatteryStatus(100, IsCharging: true));
    }

    [Theory]
    [InlineData("00" + "A2000202" + "0083", "Unsupported")]
    [InlineData("00" + "A0000202" + "0083", "Pending")]
    [InlineData("00" + "A3000202" + "0083", "Pending")]
    [InlineData("00" + "02000202" + "0083", "Ok")]
    public void ParseReply_StatusByte_MapsToReplyStatus(string hex, string expected)
    {

        Reply? reply = WlMouseProtocol.ParseReply(Convert.FromHexString(hex), WlMouseProtocol.ReadBattery);

        reply!.Status.ToString().Should().Be(expected);
    }

    [Theory]
    [InlineData("")]
    [InlineData("00")]
    [InlineData("00A100020200")]
    [InlineData("00A10002020081" + "0164")]
    public void ParseReply_EmptyShortOrOtherCommand_ReturnsNull(string hex)
    {
        Reply? reply = WlMouseProtocol.ParseReply(Convert.FromHexString(hex), WlMouseProtocol.ReadBattery);

        reply.Should().BeNull();
    }

    [Theory]
    [InlineData(0x00, 0, false, 0)]
    [InlineData(0x01, 100, true, 100)]
    [InlineData(0x00, 101, false, null)]
    [InlineData(0x02, 255, false, null)]
    public void DecodeBattery_PercentAndFlag_MapsUnknownAbove100(byte flag, byte percent, bool charging, int? expected)
    {
        BatteryStatus battery = WlMouseProtocol.DecodeBattery([flag, percent]);

        battery.Should().Be(new BatteryStatus(expected, charging));
    }

    [Theory]
    [InlineData(0x08, 125)]
    [InlineData(0x04, 250)]
    [InlineData(0x02, 500)]
    [InlineData(0x01, 1000)]
    [InlineData(0x10, 1000)]
    [InlineData(0x20, 2000)]
    [InlineData(0x40, 4000)]
    [InlineData(0x80, 8000)]
    public void DecodePollingRate_KnownCode_ReturnsHertz(byte code, int expected)
    {
        WlMouseProtocol.DecodePollingRate([0x01, code]).Should().Be(expected);
    }

    [Fact]
    public void DecodePollingRate_UnknownCode_ThrowsInvalidData()
    {
        Action act = () => WlMouseProtocol.DecodePollingRate([0x01, 0x03]);

        act.Should().ThrowExactly<InvalidDataException>().WithMessage("WLMOUSE polling rate code 0x03 is unknown.");
    }

    [Fact]
    public void DecodeDpiStages_ThreeStages_ReturnsBigEndianXY()
    {
        byte[] payload = Convert.FromHexString("0103" + "01900190" + "03200320" + "06400640");

        IReadOnlyList<DpiStage> stages = WlMouseProtocol.DecodeDpiStages(payload);

        stages.Should().Equal(new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(1600, 1600));
    }

    [Theory]
    [InlineData("0100")]
    [InlineData("0107")]
    [InlineData("010201900190")]
    [InlineData("01")]
    public void DecodeDpiStages_BadCountOrTruncated_ThrowsInvalidData(string hex)
    {
        Action act = () => WlMouseProtocol.DecodeDpiStages(Convert.FromHexString(hex));

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(3, 2)]
    [InlineData(9, 2)]
    public void DecodeActiveDpiStage_OneBasedWireValue_ClampsToStages(byte wire, int expected)
    {
        WlMouseProtocol.DecodeActiveDpiStage([0x01, wire], stageCount: 3).Should().Be(expected);
    }

    [Theory]
    [InlineData("0000000202008300", CommandKind.Read)]
    [InlineData("0000000010008100", CommandKind.Read)]
    [InlineData("0000000202010000", CommandKind.Write)]
    [InlineData("0000000202010100", CommandKind.Write)]
    [InlineData("0000000202000000", CommandKind.Forbidden)]
    [InlineData("0000000202000D00", CommandKind.Forbidden)]
    [InlineData("0000000202010200", CommandKind.Write)]
    [InlineData("0000000202040100", CommandKind.Forbidden)]
    [InlineData("0000000102008100", CommandKind.Forbidden)]
    [InlineData("000000010600" + "8B", CommandKind.Read)]
    [InlineData("000000020201" + "08", CommandKind.Write)]
    [InlineData("000000020300" + "07", CommandKind.Write)]
    [InlineData("000000020201" + "13", CommandKind.Write)]
    [InlineData("000000020203" + "01", CommandKind.Write)]
    [InlineData("000000000105" + "06", CommandKind.Write)]
    [InlineData("000000000305" + "0C", CommandKind.Write)]
    [InlineData("000000000005" + "00", CommandKind.Forbidden)]
    [InlineData("000000000005" + "04", CommandKind.Forbidden)]
    [InlineData("000000000005" + "05", CommandKind.Forbidden)]
    [InlineData("000000000105" + "09", CommandKind.Forbidden)]
    [InlineData("000000020201" + "1A", CommandKind.Forbidden)]
    [InlineData("000000020100" + "86", CommandKind.Read)]
    [InlineData("000000023A00" + "8E", CommandKind.Read)]
    [InlineData("000000020F03" + "80", CommandKind.Read)]
    [InlineData("000000020100" + "05", CommandKind.Write)]
    [InlineData("000000020700" + "0E", CommandKind.Write)]
    [InlineData("000000020603" + "00", CommandKind.Write)]
    [InlineData("000000020103" + "02", CommandKind.Forbidden)]
    public void CommandPolicy_ListedReadsAndDpiPollingActiveStageWritesPass_ResetsAndOtherWritesForbidden(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[65];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        CommandKind kind = new WlMouseCommandPolicy(WlMouseDriver.WritableFeatures).Classify(report);

        kind.Should().Be(expected);
    }

    [Theory]
    [InlineData("000000020201" + "00", CommandKind.Write)]
    [InlineData("000000020E01" + "01", CommandKind.Write)]
    [InlineData("000000020201" + "08", CommandKind.Forbidden)]
    [InlineData("000000020200" + "08", CommandKind.Forbidden)]
    [InlineData("000000000105" + "06", CommandKind.Forbidden)]
    [InlineData("000000020301" + "88", CommandKind.Read)]
    [InlineData("000000020100" + "86", CommandKind.Read)]
    [InlineData("000000020F03" + "80", CommandKind.Read)]
    [InlineData("000000020100" + "05", CommandKind.Forbidden)]
    [InlineData("000000020700" + "0E", CommandKind.Forbidden)]
    [InlineData("000000020603" + "00", CommandKind.Forbidden)]
    public void CommandPolicy_OnlyDpiAndPollingValidated_ForbidsEveryOtherWrite(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[65];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);
        WlMouseCommandPolicy policy = new(new HashSet<DeviceFeature> { DeviceFeature.DpiStages, DeviceFeature.PollingRate });

        policy.Classify(report).Should().Be(expected);
    }

    // Profiles and button remap were validated on the Miao (2026-12-19): their writes pass; macro flash (page 04) never does.
    [Theory]
    [InlineData(0xA866, "000000020100" + "86", CommandKind.Read)]
    [InlineData(0xA866, "000000020F03" + "80", CommandKind.Read)]
    [InlineData(0xA866, "000000020100" + "05", CommandKind.Write)]
    [InlineData(0xA866, "000000020700" + "0E", CommandKind.Write)]
    [InlineData(0xA867, "000000020603" + "00", CommandKind.Write)]
    [InlineData(0xA867, "000000020201" + "00", CommandKind.Write)]
    [InlineData(0xA866, "000000020604" + "00", CommandKind.Forbidden)]
    public void CommandPolicy_BeastMiaoCatalogFeatures_WritesProfilesAndButtonsButNeverMacros(int productId, string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[65];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);
        IReadOnlyList<FeatureSupport> features = DeviceCatalog.Find(0x36A7, (ushort)productId)?.Features ?? [];
        HashSet<DeviceFeature> editable = [.. features.Where(feature => feature.State == FeatureState.Editable).Select(feature => feature.Feature)];

        new WlMouseCommandPolicy(editable).Classify(report).Should().Be(expected);
    }

    [Fact]
    public async Task ReadStatusAsync_UnsupportedRequiredRead_ThrowsInvalidDataWithoutRetry()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(HandshakeReplies[0], Hex("00" + "A2000200" + "0083"));
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task ReadReceiverAsync_SilentReceiver_HasNoFirmwareAfterTwoAttempts()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().Be(new ReceiverStatus(null, null, []));
        transport.Sent.Should().HaveCount(2 + 2 + (3 * 2));
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new WlMouseCommandPolicy(WlMouseDriver.WritableFeatures).Classify([0x00, 0x00, 0x00, 0x02, 0x02, 0x00, 0x83]).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_FullHandshake_DecodesEveryFieldAndLeavesOutUnsupportedSettings()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(HandshakeReplies);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.2",
            new BatteryStatus(85, IsCharging: false),
            [new DpiStage(800, 800), new DpiStage(1600, 1600)],
            ActiveDpiStage: 1,
            PollingRateHz: 8000,
            WlMouseProtocol.Limits,
            ExpectedSettings)
        {
            Profiles = new ProfileStatus(2, 3, ["Work", "Game", "Été"], 56),
            Buttons =
            [
                new(MouseButton.Left, new ButtonAction(ButtonActionKind.MouseButton, (int)MouseButton.Left)),
                new(MouseButton.Right, new ButtonAction(ButtonActionKind.Disabled)),
                new(MouseButton.Middle, new ButtonAction(ButtonActionKind.Keyboard, 0x06, 0x01)),
                new(MouseButton.Back, new ButtonAction(ButtonActionKind.Consumer, 0xCD)),
                new(MouseButton.Forward, new ButtonAction(ButtonActionKind.Other, 0x10)),
            ],
        });
        transport.Sent[0][WlMouseProtocol.TargetOffset].Should().Be(WlMouseProtocol.MouseTarget);
        transport.Sent[3][7].Should().Be(0x02, "profile-scoped reads address the active profile");
        transport.Sent.Should().HaveCount(HandshakeReplies.Length);
    }

    [Fact]
    public async Task ReadStatusAsync_SleepingMouseRepliesPending_ResendsTheRequest()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(Hex("00" + "A0000210" + "0081"));
        transport.Reply(HandshakeReplies);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status?.PollingRateHz.Should().Be(8000);
        transport.Sent.Take(2).Should().AllSatisfy(report => report[WlMouseProtocol.CodeOffset].Should().Be(0x81));
        transport.Sent.Should().HaveCount(HandshakeReplies.Length + 1);
    }

    [Fact]
    public async Task ReadStatusAsync_NoAnswer_ReturnsNullAfter12Attempts()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().HaveCount(12);
    }

    [Fact]
    public async Task ReadStatusAsync_MouseStopsAnsweringMidRead_ThrowsDeviceNotResponding()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(HandshakeReplies[0]);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>()
            .WithMessage("WLMOUSE did not answer page 0x00 code 0x83: the mouse may be asleep or out of range.");
    }

    [Fact]
    public async Task ReadReceiverAsync_Wireless_ReadsFirmwarePairedMouseAndScreenSettingsItAnswers()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(
            Hex("00" + "A1000010" + "0081" + "01000206"),
            Hex("00" + "A1000106" + "008B" + "02000000A866"),
            Hex("00" + "A1000001" + "0586" + "01"),
            Hex("00" + "A1000001" + "058A" + "02"));
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        // The double-tap read gets no answer: 2 attempts, then the setting is left out.
        receiver.Should().Be(new ReceiverStatus(
            "2.6",
            0xA866,
            [new SettingStatus(DeviceFeature.ReceiverScreen, 1, [0, 1]), new SettingStatus(DeviceFeature.ReceiverDefaultScreen, 2, [1, 2, 3])]));
        transport.Sent.Should().HaveCount(6);
        Convert.ToHexString(transport.Sent[1][1..9]).Should().Be("0000010600" + "8B02" + "00", "spec vector 18");
        Convert.ToHexString(transport.Sent[4][1..10]).Should().Be("0000000305" + "8C0001" + "00");
    }

    [Fact]
    public async Task ReadReceiverAsync_Wired_ReturnsNullAndSendsNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: false, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().BeNull();
        transport.Sent.Should().BeEmpty();
    }

    private static byte[][] HandshakeReplies =>
        [
            Hex("00" + "A1000210" + "0081" + "00000102"),
            Hex("00" + "A1000202" + "0083" + "0055"),
            Hex("00" + "A1000201" + "0085" + "02"),
            Hex("00" + "A100020A" + "0181" + "0202" + "03200320" + "06400640"),
            Hex("00" + "A1000202" + "0182" + "0202"),
            Hex("00" + "A1000202" + "0180" + "0280"),
            Hex("00" + "A1000203" + "0188" + "028700"),
            Hex("00" + "A1000202" + "0088" + "0204"),
            Hex("00" + "A1000202" + "0189" + "0201"),
            Hex("00" + "A2000200" + "0184"),
            Hex("00" + "A1000202" + "018A" + "0200"),
            Hex("00" + "A1000202" + "018B" + "0201"),
            Hex("00" + "A1000202" + "0193" + "0200"),
            Hex("00" + "A1000202" + "0194" + "02F4"),
            Hex("00" + "A1000203" + "0087" + "02FFFF"),
            Hex("00" + "A1000202" + "0381" + "0201"),
            .. ProfileReplies,
            .. ButtonReplies,
        ];

    // Count 3, then each name: profile, byte count, UTF-8 (the last padded with zeros).
    private static byte[][] ProfileReplies =>
        [
            Hex("00" + "A1000201" + "0086" + "03"),
            Hex("00" + "A1000206" + "008E" + "0104" + "576F726B"),
            Hex("00" + "A1000206" + "008E" + "0204" + "47616D65"),
            Hex("00" + "A1000209" + "008E" + "0307" + "C38974C3A90000"),
        ];

    // Profile, button, 00, type, data length, data: left click, disabled, Ctrl+C, play/pause, macro.
    private static byte[][] ButtonReplies =>
        [
            Hex("00" + "A1000206" + "0380" + "0201000101" + "01"),
            Hex("00" + "A1000205" + "0380" + "0202000000"),
            Hex("00" + "A1000207" + "0380" + "0203000402" + "0106"),
            Hex("00" + "A1000207" + "0380" + "0204000502" + "00CD"),
            Hex("00" + "A1000208" + "0380" + "0205001003" + "000101"),
        ];

    [Fact]
    public async Task ReadStatusAsync_NoProfileCountNorButtons_LeavesThemOut()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply([.. HandshakeReplies[..16], Hex("00" + "A2000201" + "0086")]);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status?.Profiles.Should().BeNull();
        status?.Buttons.Should().BeEmpty();
        transport.Sent.Should().HaveCount(16 + 1 + (5 * 2), "the count stops at 'unsupported', each silent button gets 2 attempts");
    }

    [Fact]
    public async Task ReadStatusAsync_NoProfileNames_KeepsCountWithoutNames()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply([.. HandshakeReplies[..17], Hex("00" + "A2000200" + "008E"), .. ButtonReplies]);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status?.Profiles.Should().Be(new ProfileStatus(2, 3, [], 56));
        transport.Sent[17][1..9].Should().Equal(Hex("0000023A008E0100"), "name read of profile 1");
        transport.Sent[18][1..12].Should().Equal(Hex("0000020F0380" + "0201" + "00FF0A"), "button read of Left, profile 2");
    }

    private static SettingStatus[] ExpectedSettings =>
        [
            new(DeviceFeature.LiftOffDistance, 7, [7, 10, 20]),
            new(DeviceFeature.Debounce, 4, [.. Enumerable.Range(0, 16)]),
            new(DeviceFeature.MotionSync, 1, [0, 1]),
            new(DeviceFeature.RippleControl, 0, [0, 1]),
            new(DeviceFeature.HyperMode, 1, [0, 1]),
            new(DeviceFeature.TurboMode, 0, [0, 1]),
            new(DeviceFeature.AngleTuning, -12, [.. Enumerable.Range(-30, 61)]),
            new(DeviceFeature.SleepTimeout, 0, [30, 60, 120, 300, 600, 1800, 0]),
            new(DeviceFeature.ButtonCombinations, 1, [0, 1]),
        ];

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
