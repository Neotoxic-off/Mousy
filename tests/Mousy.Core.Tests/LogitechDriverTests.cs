using System.Collections.ObjectModel;
using Mousy.Core;
using Mousy.Core.Protocols.Logitech;

namespace Mousy.Core.Tests;

public sealed class LogitechDriverTests
{
    private const string Absent = "000000";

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
    public async Task ReadStatus_WiredMouse_ReportsWhatItAnswers()
    {
        using FakeReportTransport transport = new();
        AnswerFeatures(transport, "FF", ("2202", "09"), ("0003", "02"), ("1004", "06"), ("1000", null), ("1001", null), ("8061", "0B"), ("8060", null), ("8100", "0C"));
        transport.Answer("10FF020C000000", Long("11FF020C01"));
        transport.Answer("10FF021C000000", Long("11FF021C004D504D32000012"));

        // A report-rate notification (software ID 0) arrives first and is skipped.
        transport.Answer("10FF061C000000", "10FF0B00010300", "10FF061C600800");
        transport.Answer("10FF095C000000", Long("11FF095C00064000000640"));
        transport.Answer("10FF092C000000", Long("11FF092C0000000064E0327D000000"));
        transport.Answer("10FF0B2C000000", "10FF0B2C030000");
        transport.Answer("10FF0B1C000000", "10FF0B1C000F00");
        transport.Answer("10FF0C2C000000", "10FF0C2C010000");
        transport.Answer("10FF0C0C000000", Long("11FF0C0C01030105"));
        transport.Answer("10FF0C4C000000", "10FF0C4C000200");
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "MPM 32.00.B0012", new BatteryStatus(96, IsCharging: false), [new DpiStage(1600, 1600)], 0, 1000,
            new MouseLimits(100, 32000, 50, [125, 250, 500, 1000]), [])
        {
            Profiles = new ProfileStatus(2, 5, [], 0),
        });
    }

    [Fact]
    public async Task ReadStatus_MouseOnReceiverSlot2WithLegacyDpi_SkipsTheEmptySlot()
    {
        using FakeReportTransport transport = new();
        transport.Answer("1001000C220200", "10018F000C0800");
        AnswerFeatures(transport, "02", ("2202", null), ("2201", "04"), ("0003", null), ("1004", null), ("1000", null), ("1001", null), ("8061", null), ("8060", null), ("8100", null));
        transport.Answer("1002042C000000", "1002042C000320");
        transport.Answer("1002041C000000", Long("1102041C00019003200640"));
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(null, new BatteryStatus(null, IsCharging: false), [new DpiStage(800, 800)], 0, 0, new MouseLimits(400, 1600, 1, []), []));
    }

    [Fact]
    public async Task ReadStatus_ReceiverWhoseMouseSleeps_IsNullAfterProbingEverySlot()
    {
        using FakeReportTransport transport = new();
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Select(Convert.ToHexString).Should().Equal(
            "1001000C220200", "1002000C220200", "1003000C220200", "1004000C220200", "1005000C220200", "1006000C220200");
    }

    [Fact]
    public async Task ReadStatus_SlotAnsweringUnreachable_IsNull()
    {
        // HID++ 1.0 error 09: paired, but asleep or out of range (spec 3.3).
        using FakeReportTransport transport = new();
        transport.Answer("1001000C220200", "10018F000C0900");
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: true);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
    }

    [Fact]
    public async Task ReadStatus_LongOnlyCable_ProbesInLongReportsOnFFThen01()
    {
        using FakeReportTransport transport = new();
        using LogitechDriver driver = new(transport, longReportsOnly: true, isReceiver: false);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        transport.Sent.Select(Convert.ToHexString).Should().Equal(Long("11FF000C2202"), Long("1101000C2202"));
    }

    [Fact]
    public async Task ReadStatus_MouseFallingAsleepMidRead_ThrowsDeviceNotResponding()
    {
        using FakeReportTransport transport = new();
        transport.Answer("10FF000C220200", "10FF000C090000");
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: false);

        Func<Task> act = () => driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<DeviceNotRespondingException>();
    }

    [Fact]
    public async Task ReadReceiver_Receiver_IsAStatusWithNothingRead()
    {
        using FakeReportTransport transport = new();
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: true);

        ReceiverStatus? status = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new ReceiverStatus(null, null, []));
    }

    [Fact]
    public async Task ReadReceiver_Cable_IsNull()
    {
        using FakeReportTransport transport = new();
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: false);

        ReceiverStatus? status = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRefusedWithoutSending(string method, Func<IMouseDriver, Func<Task>> set)
    {
        ArgumentNullException.ThrowIfNull(set);
        using FakeReportTransport transport = new();
        using LogitechDriver driver = new(transport, longReportsOnly: false, isReceiver: false);

        Func<Task> act = set(driver);

        await act.Should().ThrowExactlyAsync<NotSupportedException>(method);
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Create_WiredMouse_OpensItsShortAndLongCollections()
    {
        HidInterfaceInfo shortReports = Collection(0xFF00, 1, outputLength: 7);
        HidInterfaceInfo longReports = Collection(0xFF00, 2, outputLength: 20);
        FakeOpener opener = new();

        using IMouseDriver? driver = new LogitechFamily().Create(Device(Collection(0x0001, 2, outputLength: 0), shortReports, longReports), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeOfType<LogitechDriver>();
        opener.Opened.Should().ContainSingle().Which.Should().Equal(shortReports, longReports);
    }

    [Fact]
    public void Create_NoShortCollection_OpensTheLongOneOnly()
    {
        HidInterfaceInfo longReports = Collection(0xFF00, 2, outputLength: 20);
        FakeOpener opener = new();

        using IMouseDriver? driver = new LogitechFamily().Create(Device(longReports), opener, (_, _) => Task.CompletedTask);

        opener.Opened.Should().ContainSingle().Which.Should().Equal(longReports);
    }

    [Theory]
    [InlineData(0x046D, 0xFF43, 2, 20)] // Bluetooth / PRO X3 page
    [InlineData(0x046D, 0xFF00, 2, 0)] // no output report
    [InlineData(0x046D, 0x0001, 2, 20)] // the mouse collection itself
    [InlineData(0x1532, 0xFF00, 2, 20)] // another vendor
    public void Create_NoHidppLongCollection_IsNullAndOpensNothing(int vendorId, int usagePage, int usage, int outputLength)
    {
        FakeOpener opener = new();

        using IMouseDriver? driver = new LogitechFamily().Create(
            Device(Collection((ushort)usagePage, (ushort)usage, outputLength), (ushort)vendorId), opener, (_, _) => Task.CompletedTask);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    // Answers root getFeature on this device index for each feature: its index, or absent when null.
    private static void AnswerFeatures(FakeReportTransport transport, string device, params (string Feature, string? Index)[] features)
    {
        foreach ((string feature, string? index) in features)
        {
            transport.Answer($"10{device}000C{feature}00", $"10{device}000C{(index is null ? Absent : index + "0000")}");
        }
    }

    private static string Long(string hex) => hex.PadRight(40, '0');

    private static DetectedDevice Device(HidInterfaceInfo collection, ushort vendorId) =>
        new(vendorId, 0xC08B, "Logitech G502 Hero", DeviceKind.Mouse, DeviceSupport.ReadOnly, [], [collection]);

    private static DetectedDevice Device(params HidInterfaceInfo[] collections) =>
        new(0x046D, 0xC08B, "Logitech G502 Hero", DeviceKind.Mouse, DeviceSupport.ReadOnly, [], collections);

    private static HidInterfaceInfo Collection(ushort usagePage, ushort usage, int outputLength) =>
        new($@"\\?\hid#vid_046d&pid_c08b&mi_01&col0{usage}", 0x046D, 0xC08B, 1, usagePage, usage, "G502 HERO", 0, 0, outputLength, outputLength);

    private sealed class FakeOpener : IHidOpener
    {
        public Collection<IReadOnlyList<HidInterfaceInfo>> Opened { get; } = [];

        public IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections)
        {
            Opened.Add(collections);
            return new FakeReportTransport();
        }

        public IHidTransport OpenFeature(HidInterfaceInfo collection) => throw new NotSupportedException("Logitech opens report collections only.");

        public IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName) =>
            throw new NotSupportedException("Logitech opens report collections only.");
    }
}
