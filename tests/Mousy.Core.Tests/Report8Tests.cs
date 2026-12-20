using System.Collections.ObjectModel;
using Mousy.Core;
using Mousy.Core.Protocols.Report8;

namespace Mousy.Core.Tests;

// Captured frames: ATK HUB driving a VXE R1 Pro (firmware 1.20) through its 3554:F58A receiver, OpenMouse mouse-protocol
// captures/vxe-r1-pro/receiver-atk-hub.txt (commit 69cc6b9d). The capture leaves out the report ID; these frames add it.
public sealed class Report8Tests
{
    private const ushort GWolvesVendorId = 0x33E4;
    private static readonly int[] DebounceChoices = [.. Enumerable.Range(0, 16)];
    private static readonly Report8Model FiftyStepModel = new(new MouseLimits(50, 26000, 50, [125, 250, 500, 1000]), Report8DpiFormat.FiftyStep);

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.Debounce, 2, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Theory]
    [InlineData(0x0060, 8, "080800006008" + "00000000000000000000" + "DD")]
    [InlineData(0x00A9, 10, "08080000A90A" + "00000000000000000000" + "92")]
    [InlineData(0x0000, 10, "08080000000A" + "00000000000000000000" + "3B")]
    public void BuildFlashRead_CapturedRequest_MatchesByteForByte(int address, int length, string expected)
    {
        byte[] request = Report8Protocol.BuildFlashRead(new FlashRead((ushort)address, (byte)length));

        Convert.ToHexString(request).Should().Be(expected);
    }

    [Theory]
    [InlineData(0x04, "49")]
    [InlineData(0x12, "3B")]
    [InlineData(0x1D, "30")]
    public void BuildRequest_CapturedPlainCommand_IsCommandZerosAndChecksum(byte command, string checksum)
    {
        byte[] request = Report8Protocol.BuildRequest(command);

        Convert.ToHexString(request).Should().Be($"08{command:X2}" + new string('0', 28) + checksum);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public void BuildFlashRead_LengthOutsideOneToTen_Throws(int length)
    {
        Action act = () => Report8Protocol.BuildFlashRead(new FlashRead(0x0000, (byte)length));

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ParseReply_CapturedSystemRow_IsItsTenDataBytes()
    {
        byte[]? data = Report8Protocol.ParseReply(Hex("08" + "080000000A" + "01540451035200550055" + "92"));

        Convert.ToHexString(data ?? []).Should().Be("01540451035200550055");
    }

    [Theory]
    [InlineData("08" + "1D01" + "00000000000000000000000000" + "2F")] // captured: no receiver firmware on this link
    [InlineData("08" + "080000000A" + "01540451035200550055" + "93")] // checksum off by one
    [InlineData("08" + "080000000A" + "015404510352005500")] // short
    public void ParseReply_RefusedCorruptOrShortReply_IsNull(string hex)
    {
        Report8Protocol.ParseReply(Hex(hex)).Should().BeNull();
    }

    [Theory]
    [InlineData("080800000A02", true)]
    [InlineData("080800000A04", false)] // another length
    [InlineData("080800000C02", false)] // another address
    [InlineData("080400000002", false)] // another command
    public void IsReplyTo_FlashRead_NeedsTheSameCommandAddressAndLength(string replyPrefix, bool expected)
    {
        byte[] request = Report8Protocol.BuildFlashRead(Report8Protocol.LiftOff);

        Report8Protocol.IsReplyTo(Frame(replyPrefix), request).Should().Be(expected);
    }

    [Theory]
    [InlineData("07070047", (int)Report8DpiFormat.FiftyStep, 400, 400)] // captured stage 1
    [InlineData("3F3F00D7", (int)Report8DpiFormat.FiftyStep, 3200, 3200)] // captured stage 3
    [InlineData("3E3F00D8", (int)Report8DpiFormat.FiftyStep, 3150, 3200)] // separate axes
    [InlineData("4F4F00B7", (int)Report8DpiFormat.TenStep, 800, 800)] // pulsar/index.ts: 800 DPI is raw 79, flags 0
    [InlineData("3F3F6671", (int)Report8DpiFormat.TenStep, 26000, 26000)] // pulsarEncodeDpi(26000)
    [InlineData("01010053", (int)Report8DpiFormat.Paw3395Se, 50, 50)]
    [InlineData("08080045", (int)Report8DpiFormat.Paw3395Se, 350, 350)] // code 7 is skipped, so 8 is the seventh step
    public void DecodeDpiStage_Record_IsItsDpiPerAxis(string hex, int format, int x, int y)
    {
        Report8Protocol.DecodeDpiStage(Hex(hex), (Report8DpiFormat)format).Should().Be(new DpiStage(x, y));
    }

    [Theory]
    [InlineData("07070048", (int)Report8DpiFormat.FiftyStep)] // check byte wrong
    [InlineData("07070047", (int)Report8DpiFormat.Paw3395Se)] // code 7 is not a PAW3395SE step
    [InlineData("0707", (int)Report8DpiFormat.FiftyStep)]
    public void DecodeDpiStage_InvalidRecord_IsNull(string hex, int format)
    {
        Report8Protocol.DecodeDpiStage(Hex(hex), (Report8DpiFormat)format).Should().BeNull();
    }

    [Theory]
    [InlineData(8, 125)]
    [InlineData(1, 1000)]
    [InlineData(16, 2000)]
    [InlineData(64, 8000)]
    [InlineData(0, null)]
    [InlineData(3, null)]
    public void DecodePollingRate_Code_IsItsRateOrNull(int code, int? expected)
    {
        Report8Protocol.DecodePollingRate(code).Should().Be(expected);
    }

    [Theory]
    [InlineData(3, 7)]
    [InlineData(1, 10)]
    [InlineData(2, 20)]
    [InlineData(0, null)]
    public void DecodeLiftOff_Code_IsItsTenthsOfAMillimetreOrNull(int code, int? expected)
    {
        Report8Protocol.DecodeLiftOff(code).Should().Be(expected);
    }

    [Theory]
    [InlineData("0451", 4)]
    [InlineData("0452", null)]
    [InlineData("04", null)]
    public void CheckedByte_ValueAndCheckByte_IsTheValueOnlyWhenTheySumTo55(string hex, int? expected)
    {
        Report8Protocol.CheckedByte(Hex(hex), 0).Should().Be(expected);
    }

    [Theory]
    [InlineData("1400", 20, false)] // captured
    [InlineData("6401", 100, true)]
    [InlineData("FF00", null, false)]
    public void DecodeBattery_PercentAndCharging_IsItsStatus(string hex, int? percent, bool isCharging)
    {
        Report8Protocol.DecodeBattery(Hex(hex)).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Theory]
    [InlineData("0120", "1.20")] // captured, firmware 1.20
    [InlineData("0218", "2.18")]
    [InlineData("01", null)]
    public void DecodeFirmware_MajorMinor_PrintsTheMinorInHex(string hex, string? expected)
    {
        Report8Protocol.DecodeFirmware(Hex(hex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("0804", CommandKind.Read)]
    [InlineData("0812", CommandKind.Read)]
    [InlineData("081D", CommandKind.Read)]
    [InlineData("08080000000A", CommandKind.Read)]
    [InlineData("08080000AF0A", CommandKind.Read)] // ends exactly at the end of the settings block
    [InlineData("08080000B00A", CommandKind.Forbidden)] // one byte past it
    [InlineData("080800010000", CommandKind.Forbidden)] // length 0
    [InlineData("08080000000B", CommandKind.Forbidden)] // length 11
    [InlineData("08080000000201", CommandKind.Forbidden)] // a read carrying data
    [InlineData("08040000000001", CommandKind.Forbidden)] // a plain read carrying data
    [InlineData("08040100", CommandKind.Forbidden)] // non-zero status
    [InlineData("08070000000201540000", CommandKind.Forbidden)] // flash write
    [InlineData("08070000A9020451", CommandKind.Forbidden)] // flash write of a known setting
    [InlineData("0801", CommandKind.Forbidden)] // handshake
    [InlineData("080300000000010000", CommandKind.Forbidden)] // host control on
    [InlineData("0803", CommandKind.Forbidden)] // host control query, its reply carries the radio identity
    [InlineData("0805", CommandKind.Forbidden)] // pairing
    [InlineData("0806", CommandKind.Forbidden)] // pairing result / macro key
    [InlineData("0809", CommandKind.Forbidden)] // factory reset
    [InlineData("080D", CommandKind.Forbidden)] // USB upgrade mode
    [InlineData("080E", CommandKind.Forbidden)] // current profile (not needed)
    [InlineData("080F", CommandKind.Forbidden)] // profile switch
    [InlineData("0810", CommandKind.Forbidden)] // model id (not needed)
    [InlineData("0813", CommandKind.Forbidden)] // receiver leaves pairing
    [InlineData("0814", CommandKind.Forbidden)] // receiver lighting write
    [InlineData("0815", CommandKind.Forbidden)] // receiver lighting read (not needed)
    [InlineData("0817", CommandKind.Forbidden)] // unknown
    [InlineData("082B", CommandKind.Forbidden)] // signal strength (not needed)
    [InlineData("082E", CommandKind.Forbidden)] // sensor calibration
    [InlineData("085A", CommandKind.Forbidden)] // upgrade error report
    [InlineData("085B", CommandKind.Forbidden)] // upgrade status report
    [InlineData("0904", CommandKind.Forbidden)] // another report ID
    public void CommandPolicy_Frame_OnlyAllowedReadsPass(string prefix, CommandKind expected)
    {
        new Report8CommandPolicy().Classify(Frame(prefix)).Should().Be(expected);
    }

    [Theory]
    [InlineData("0804000000000000000000000000000000")] // checksum wrong
    [InlineData("08040000000000000000000000000000")] // one byte short
    public void CommandPolicy_MalformedFrame_IsForbidden(string hex)
    {
        new Report8CommandPolicy().Classify(Hex(hex)).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_CapturedVxeValues_DecodesEveryField()
    {
        using FakeReportTransport transport = MouseAnswering();
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1.20", new BatteryStatus(20, false),
            [new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(3200, 3200), new DpiStage(1200, 1200)], 3, 1000,
            FiftyStepModel.Limits,
            [
                new SettingStatus(DeviceFeature.LiftOffDistance, 10, [7, 10, 20]),
                new SettingStatus(DeviceFeature.Debounce, 4, DebounceChoices),
                new SettingStatus(DeviceFeature.MotionSync, 0, [0, 1]),
            ]));
        transport.Sent.Should().OnlyContain(report => new Report8CommandPolicy().Classify(report) == CommandKind.Read);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRequest()
    {
        using FakeReportTransport transport = new();
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadStatusAsync_ReceiverRefusingTheFirstRead_IsNull()
    {
        using FakeReportTransport transport = new();
        transport.Answer(Request(Report8Protocol.SystemRow), Convert.ToHexString(Frame("080801000006" + "015404510352")));
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_MouseStopsAnsweringMidRead_ThrowsDeviceNotResponding()
    {
        using FakeReportTransport transport = new();
        AnswerFlash(transport, Report8Protocol.SystemRow, "015404510352");
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: true);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Fact]
    public async Task ReadStatusAsync_UnknownPollingCode_ThrowsInvalidData()
    {
        using FakeReportTransport transport = new();
        AnswerFlash(transport, Report8Protocol.SystemRow, "035204510352");
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: false);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>();
    }

    [Theory]
    [InlineData("081D01", null)] // captured refusal
    [InlineData("081D00000002" + "0105", "1.05")]
    public async Task ReadReceiverAsync_Receiver_ReportsItsFirmwareWhenItAnswers(string replyPrefix, string? firmware)
    {
        using FakeReportTransport transport = new();
        transport.Answer(Convert.ToHexString(Report8Protocol.BuildRequest(Report8Protocol.ReadReceiverFirmware)), Convert.ToHexString(Frame(replyPrefix)));
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: true);

        ReceiverStatus? status = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new ReceiverStatus(firmware, null, []));
    }

    [Fact]
    public async Task ReadReceiverAsync_MouseOnCable_IsNullWithoutSending()
    {
        using FakeReportTransport transport = new();
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: false);

        ReceiverStatus? status = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRefusedWithoutSending(string method, Func<IMouseDriver, Func<Task>> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        using FakeReportTransport transport = new();
        using Report8Driver driver = new(transport, FiftyStepModel, isReceiver: true);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_CatalogMouse_OpensItsReport8CollectionOnly()
    {
        HidInterfaceInfo config = Collection(0xFF02, 0x0002, reportLength: 17);
        FakeOpener opener = new();

        using IMouseDriver? driver = new Report8Family().Create(
            Device(0x3854, Collection(0x0001, 0x0002, reportLength: 0), Collection(0xFF02, 0x0002, reportLength: 64), config), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<Report8Driver>();
        opener.Opened.Should().ContainSingle().Which.Should().Be(config);
    }

    [Theory]
    [InlineData(0x3854, 0xFF02, 64)] // no 16-byte report collection
    [InlineData(0x3854, 0x0001, 17)] // not vendor-defined
    [InlineData(0x5618, 0xFF02, 17)] // a G-Wolves id outside the catalog
    [InlineData(0x5418, 0xFF02, 17)] // Hati-S Plus, waiting for proof
    public void Create_NoCatalogModelOrNoConfigCollection_IsNullAndOpensNothing(int productId, int usagePage, int reportLength)
    {
        FakeOpener opener = new();

        using IMouseDriver? driver = new Report8Family().Create(
            Device((ushort)productId, Collection((ushort)usagePage, 0x0002, reportLength)), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryReport8Id_IsReadOnlyWithMacrosBlocked()
    {
        KnownDevice[] report8 = [.. DeviceCatalog.All.Where(device => DeviceCatalog.Report8ModelOf(device.VendorId, device.ProductId) is not null)];

        report8.Select(device => device.Id).Should().BeEquivalentTo("3554:F58F", "3554:F58E", "33E4:3854");
        report8.Should().AllSatisfy(device => device.Features.Should().OnlyContain(feature =>
            feature.State == (feature.Feature == DeviceFeature.Macros ? FeatureState.Blocked : FeatureState.NotValidated)));
    }

    // Values from the capture, framed for Mousy's read lengths: one stage per read and 4 bytes at 0xA9.
    private static FakeReportTransport MouseAnswering()
    {
        FakeReportTransport transport = new();
        AnswerFlash(transport, Report8Protocol.SystemRow, "015404510352");
        AnswerFlash(transport, Report8Protocol.DpiStageRead(0), "07070047");
        AnswerFlash(transport, Report8Protocol.DpiStageRead(1), "0F0F0037");
        AnswerFlash(transport, Report8Protocol.DpiStageRead(2), "3F3F00D7");
        AnswerFlash(transport, Report8Protocol.DpiStageRead(3), "17170027");
        AnswerFlash(transport, Report8Protocol.LiftOff, "0154");
        AnswerFlash(transport, Report8Protocol.DebounceAndMotionSync, "04510055");
        transport.Answer(Convert.ToHexString(Report8Protocol.BuildRequest(Report8Protocol.ReadBattery)), Convert.ToHexString(Frame("080400000002" + "14000DFA")));
        transport.Answer(Convert.ToHexString(Report8Protocol.BuildRequest(Report8Protocol.ReadFirmware)), Convert.ToHexString(Frame("081200000002" + "0120")));
        return transport;
    }

    private static void AnswerFlash(FakeReportTransport transport, FlashRead read, string dataHex) =>
        transport.Answer(Request(read), Convert.ToHexString(Frame($"080800{read.Address:X4}{read.Length:X2}" + dataHex)));

    private static string Request(FlashRead read) => Convert.ToHexString(Report8Protocol.BuildFlashRead(read));

    // Report ID and the given bytes, zero-padded to 16 bytes, then the byte that makes the frame sum to 0x55.
    private static byte[] Frame(string prefixHex)
    {
        ArgumentNullException.ThrowIfNull(prefixHex);
        byte[] body = Hex(prefixHex.PadRight(32, '0'));
        int sum = body.Sum(value => value);
        return [.. body, (byte)((0x55 - sum) & 0xFF)];
    }

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);

    private static DetectedDevice Device(ushort productId, params HidInterfaceInfo[] collections) =>
        new(GWolvesVendorId, productId, "G-Wolves 8K receiver", DeviceKind.Mouse, DeviceSupport.ReadOnly, [], collections);

    private static HidInterfaceInfo Collection(ushort usagePage, ushort usage, int reportLength) =>
        new($@"\\?\hid#vid_33e4&pid_3854&mi_01&col{usagePage:x4}", GWolvesVendorId, 0x3854, 1, usagePage, usage, "8K receiver", 0, 0, reportLength, reportLength);

    private sealed class FakeOpener : IHidOpener
    {
        public Collection<HidInterfaceInfo> Opened { get; } = [];

        public IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections)
        {
            foreach (HidInterfaceInfo collection in collections)
            {
                Opened.Add(collection);
            }

            return new FakeReportTransport();
        }

        public IHidTransport OpenFeature(HidInterfaceInfo collection) => throw new NotSupportedException("Report-8 mice open report collections only.");

        public IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName) =>
            throw new NotSupportedException("Report-8 mice open report collections only.");
    }
}
