using Mousy.Core;
using Mousy.Core.Protocols.Redragon;

namespace Mousy.Core.Tests;

// M908 replies rebuilt from OpenMouse captures/redragon-m908/memory-dump.hex (commit 69cc6b9): profile 1, 500 Hz, stage 3.
// M612 values from captures/redragon-m612/openmouse-hardware-test.json: 800/1000/2000/3000/4000 DPI, stage 3, 500 Hz.
public sealed class RedragonTests
{
    private const ushort M908 = 0xFC4D;
    private const ushort M612 = 0xFC61;

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.PollingRate, 1000, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Fact]
    public void BuildRead_ActiveProfile_IsReportTwoF2AddressLittleEndianLengthPaddedTo16Bytes()
    {
        Convert.ToHexString(RedragonProtocol.BuildRead(0x002C, 1)).Should().Be("02F22C0001" + new string('0', 22));
    }

    [Theory]
    [InlineData(0x0000, 0)]
    [InlineData(0x0000, 9)]
    [InlineData(0x04FC, 8)]
    public void BuildRead_EmptyLongOrPastTheSettingsMemory_Throws(int address, int length)
    {
        Action act = () => RedragonProtocol.BuildRead((ushort)address, (byte)length);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ParseReply_M908DumpSlot_ReturnsItsFiveBytes()
    {
        byte[]? data = RedragonProtocol.ParseReply(Reply(0x0044, 0x60, "0146004600"), 0x0044, 5, 0x60);

        Convert.ToHexString(data ?? []).Should().Be("0146004600");
    }

    [Theory]
    [InlineData("0208446005" + "00FAFA" + "0146004600", 0x32)]
    [InlineData("0208456005" + "00FAFA" + "0146004600", 0x60)]
    [InlineData("0208446004" + "00FAFA" + "0146004600", 0x60)]
    [InlineData("0208446005" + "000000" + "0146004600", 0x60)]
    [InlineData("0308446005" + "00FAFA" + "0146004600", 0x60)]
    [InlineData("0208446005" + "00FAFA" + "01460046", 0x60)]
    [InlineData("00000000000000000000000000000000", 0x60)]
    public void ParseReply_OtherAddressBaseLengthFillOrShortReply_ReturnsNull(string hex, int replyBase)
    {
        RedragonProtocol.ParseReply(Convert.FromHexString(hex), 0x0044, 5, (byte)replyBase).Should().BeNull();
    }

    [Theory]
    [InlineData(4, 0, 200)]
    [InlineData(70, 0, 3100)]
    [InlineData(140, 0, 6200)]
    [InlineData(140, 1, 12400)]
    [InlineData(5, 0, 220)]
    public void DecodeM724Dpi_Code_IsItsTableValueOrTheLinearScale(int value, int range, int expected)
    {
        RedragonProtocol.DecodeM724Dpi((byte)value, (byte)range).Should().Be(expected);
    }

    [Theory]
    [InlineData(14, 0, 500)]
    [InlineData(106, 0, 4000)]
    [InlineData(54, 1, 4100)]
    [InlineData(106, 1, 8000)]
    [InlineData(200, 0, 7550)]
    [InlineData(10, 1, 750)]
    public void DecodeM612Dpi_Code_IsItsSliderLabelOrTheLinearScale(int value, int range, int expected)
    {
        RedragonProtocol.DecodeM612Dpi((byte)value, (byte)range).Should().Be(expected);
    }

    [Theory]
    [InlineData(0x01, 1000)]
    [InlineData(0x02, 500)]
    [InlineData(0x04, 250)]
    [InlineData(0x08, 125)]
    public void DecodePollingRate_Code_IsOneThousandDividedByIt(int code, int expected)
    {
        RedragonProtocol.DecodePollingRate((byte)code).Should().Be(expected);
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0x03)]
    public void DecodePollingRate_UnknownCode_Throws(int code)
    {
        Action act = () => RedragonProtocol.DecodePollingRate((byte)code);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(1, 0, 0x0044)]
    [InlineData(1, 4, 0x005C)]
    [InlineData(5, 4, 0x032C)]
    public void SlotAddress_ProfileAndStage_IsBasePlusTwoPlusSixPerStage(int profile, int stage, int expected)
    {
        RedragonProtocol.SlotAddress(profile - 1, stage).Should().Be((ushort)expected);
    }

    [Theory]
    [InlineData("02F22C0001", CommandKind.Read)]
    [InlineData("02F2F80408", CommandKind.Read)]
    [InlineData("02F2FC0408", CommandKind.Forbidden)]
    [InlineData("02F2440000", CommandKind.Forbidden)]
    [InlineData("02F2440009", CommandKind.Forbidden)]
    [InlineData("02F22C000101", CommandKind.Forbidden)]
    [InlineData("02F32C00010000000001", CommandKind.Forbidden)]
    [InlineData("02F10204", CommandKind.Forbidden)]
    [InlineData("02F500", CommandKind.Forbidden)]
    [InlineData("02F501", CommandKind.Forbidden)]
    [InlineData("03F22C0001", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyF2ReadsInsideTheSettingsMemoryPass(string prefixHex, CommandKind expected)
    {
        byte[] report = new byte[RedragonProtocol.ReportLength];
        Convert.FromHexString(prefixHex).CopyTo(report, 0);

        new RedragonCommandPolicy().Classify(report).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_WrongLength_IsForbidden()
    {
        new RedragonCommandPolicy().Classify(Convert.FromHexString("02F22C0001")).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_M908MemoryDump_DecodesStagesAndPolling()
    {
        using FakeHidTransport transport = new();
        transport.Reply(M908DumpReplies);
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M908]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            null,
            new BatteryStatus(null, false),
            [new DpiStage(3100, 3100), new DpiStage(3500, 3500), new DpiStage(4500, 4500), new DpiStage(5000, 5000), new DpiStage(6200, 6200)],
            ActiveDpiStage: 2,
            PollingRateHz: 500,
            new MouseLimits(200, 12400, 100, [125, 250, 500, 1000]),
            []));
        transport.Sent.Should().HaveCount(M908DumpReplies.Length);
    }

    [Fact]
    public async Task ReadStatusAsync_M612HardwareTestValues_DecodesTheSliderLabels()
    {
        using FakeHidTransport transport = new();
        transport.Reply(
            Reply(0x002C, 0x32, "00"),
            Reply(0x0042, 0x32, "02"),
            Reply(0x0044, 0x32, "0115001500"),
            Reply(0x004A, 0x32, "011B001B00"),
            Reply(0x0050, 0x32, "0135003500"),
            Reply(0x0056, 0x32, "014F004F00"),
            Reply(0x005C, 0x32, "016A006A00"),
            Reply(0x0032, 0x32, "02"));
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M612]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status!.DpiStages.Select(stage => stage.X).Should().Equal(800, 1000, 2000, 3000, 4000);
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterOneRead()
    {
        using FakeHidTransport transport = new();
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M908]);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Should().ContainSingle();
    }

    [Fact]
    public async Task ReadStatusAsync_MouseStopsAnsweringMidRead_ThrowsDeviceNotResponding()
    {
        using FakeHidTransport transport = new();
        transport.Reply(Reply(0x002C, 0x60, "00"));
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M908]);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Fact]
    public async Task ReadStatusAsync_ProfileOutsideFive_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new();
        transport.Reply(Reply(0x002C, 0x60, "05"));
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M908]);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRefusedWithoutSending(string method, Func<IMouseDriver, Func<Task>> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        using FakeHidTransport transport = new();
        using RedragonDriver driver = new(transport, RedragonProtocol.Models[M908]);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_KnownModelWithItsVendorCollection_BuildsADriver()
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new RedragonFamily().Create(Detected(M908, 0xFFA0), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<RedragonDriver>();
        opener.Opened.Should().ContainSingle().Which.UsagePage.Should().Be(0xFFA0);
    }

    [Theory]
    [InlineData(0xFC38, 0xFFA0)]
    [InlineData(0xFC4D, 0x000C)]
    public void Create_ModelWithoutCodecOrWithoutVendorCollection_IsNull(int productId, int usagePage)
    {
        RecordingOpener opener = new();

        using IMouseDriver? driver = new RedragonFamily().Create(Detected((ushort)productId, (ushort)usagePage), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryRedragonId_IsReadOnlyWithMacrosBlocked()
    {
        DeviceCatalog.All.Where(device => device.VendorId == 0x04D9).Should().HaveCount(2).And.AllSatisfy(device =>
            device.Features.Should().OnlyContain(feature =>
                feature.State == (feature.Feature == DeviceFeature.Macros ? FeatureState.Blocked : FeatureState.NotValidated)));
    }

    // Active profile, active stage, the five stage slots, polling (0x2C, 0x42, 0x44 + 6n, 0x32).
    private static byte[][] M908DumpReplies =>
        [
            Reply(0x002C, 0x60, "00"),
            Reply(0x0042, 0x60, "02"),
            Reply(0x0044, 0x60, "0146004600"),
            Reply(0x004A, 0x60, "014F004F00"),
            Reply(0x0050, 0x60, "0166006600"),
            Reply(0x0056, 0x60, "0171007100"),
            Reply(0x005C, 0x60, "018C008C00"),
            Reply(0x0032, 0x60, "02"),
        ];

    private static byte[] Reply(int address, int replyBase, string dataHex)
    {
        byte[] data = Convert.FromHexString(dataHex);
        byte[] report = new byte[RedragonProtocol.ReportLength];
        byte[] header = [0x02, 0x08, (byte)(address & 0xFF), (byte)(replyBase + (address >> 8)), (byte)data.Length, 0x00, 0xFA, 0xFA];
        header.CopyTo(report, 0);
        data.CopyTo(report, header.Length);
        return report;
    }

    private static DetectedDevice Detected(ushort productId, ushort usagePage) =>
        new(0x04D9, productId, "Redragon", DeviceKind.Mouse, DeviceSupport.ReadOnly, [],
            [new HidInterfaceInfo(@"\\?\hid#mi_02", 0x04D9, productId, 2, usagePage, 0x01, "Redragon", FeatureReportLength: 16)]);
}
