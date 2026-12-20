using System.Collections.ObjectModel;
using Mousy.Core;
using Mousy.Core.Protocols.Razer;

namespace Mousy.Core.Tests;

public sealed class RazerDriverTests
{
    private const ushort RazerVendorId = 0x1532;
    private const string Firmware21 = "021F0000000200810201";
    private const string Battery25 = "021F0000000207800040";
    private const string NotCharging = "021F0000000207840000";
    private const string Polling1000 = "021F00000001008501";

    // OpenMouse's stage vector: 400, 800, 1600, 3200, 6400 DPI, the third active.
    private const string Stages = "021F000000260486" + "000305" + "01019001900000" + "02032003200000" + "03064006400000" + "040C800C800000" + "05190019000000";

    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    // Codec facts of two ids waiting for hardware proof (docs/protocols/razer.md section 7.1), so not in the catalog.
    private static readonly RazerModel DeathAdderV2 =
        new(0x0084, "Razer DeathAdder V2", DeviceCatalog.WiredConnection, 0x3F, 20_000, [125, 250, 500, 1000], TimeSpan.FromMicroseconds(600), RazerBattery.None)
        {
            DpiStore = 0x00,
        };

    private static readonly RazerModel DeathAdderV2ProReceiver =
        new(0x007D, "Razer DeathAdder V2 Pro", "HyperSpeed receiver", 0x3F, 20_000, [125, 250, 500, 1000], TimeSpan.FromMicroseconds(59_900), RazerBattery.LevelAndCharging)
        {
            DpiStagesTransactionId = 0xFF,
        };

    [Fact]
    public void Create_DeathAdderV3ProReceiver_OpensItsMouseCollectionWithTheSynapseLock()
    {
        HidInterfaceInfo mouse = Collection(0x00B7, 0, 0x0001, 0x0002);
        FakeOpener opener = new();

        using IMouseDriver? driver = new RazerFamily().Create(
            Device(RazerVendorId, 0x00B7, Collection(0x00B7, 1, 0x0001, 0x0006), mouse, Collection(0x00B7, 2, 0x0001, 0x0080)), opener, NoDelay);

        driver.Should().NotBeNull();
        opener.Opened.Should().Equal((mouse, @"Global\RazerLinkReadWriteGuardMutex"));
    }

    [Theory]
    [InlineData(RazerVendorId, 0x00B7, 0, 0x0001, 0x0006, 91)] // keyboard collection
    [InlineData(RazerVendorId, 0x00B7, 3, 0x000C, 0x0001, 91)] // consumer collection of a model that answers on MI_00
    [InlineData(RazerVendorId, 0x0099, 3, 0x000C, 0x0001, 91)] // Basilisk V3: waiting for hardware proof, not in the table
    [InlineData(RazerVendorId, 0x00B7, 0, 0x0001, 0x0002, 65)] // feature report too short for the 90-byte frame
    [InlineData(RazerVendorId, 0x005C, 0, 0x0001, 0x0002, 91)] // Razer id outside the table: no audited transaction id
    [InlineData(0x046D, 0x00B7, 0, 0x0001, 0x0002, 91)] // another vendor
    public void Create_AnythingButTheModelsControlCollection_OpensNothing(int vendorId, int productId, int interfaceNumber, int usagePage, int usage, int featureLength)
    {
        HidInterfaceInfo collection = Collection((ushort)productId, interfaceNumber, (ushort)usagePage, (ushort)usage, featureLength, (ushort)vendorId);
        FakeOpener opener = new();

        using IMouseDriver? driver = new RazerFamily().Create(Device((ushort)vendorId, (ushort)productId, collection), opener, NoDelay);

        driver.Should().BeNull();
        opener.Opened.Should().BeEmpty();
    }

    [Fact]
    public void MouseDrivers_DetectedRazer_GetsTheRazerDriver()
    {
        IReadOnlyList<DetectedDevice> detected = DeviceDetector.Detect([Collection(0x00C1, 0, 0x0001, 0x0002)]);
        FakeOpener opener = new();

        using IMouseDriver? driver = MouseDrivers.Create(detected[0], opener, NoDelay);

        driver.Should().BeOfType<RazerDriver>();
    }

    [Fact]
    public async Task ReadStatusAsync_DeathAdderV3ProReceiver_ReturnsWhatTheMouseAnswers()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(Reply(Firmware21), Reply(Battery25), Reply(NotCharging), Reply(Stages), Reply(Polling1000));
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        DpiStage[] stages = [new(400, 400), new(800, 800), new(1600, 1600), new(3200, 3200), new(6400, 6400)];
        status.Should().Be(new MouseStatus("2.1", new BatteryStatus(25, IsCharging: false), stages, 2, 1000, new MouseLimits(100, 30_000, 50, [125, 250, 500, 1000]), []));
        exchange.Sent.Select(report => (report[2], report[7], report[8])).Should().Equal(
            ((byte)0x1F, (byte)0x00, (byte)0x81), ((byte)0x1F, (byte)0x07, (byte)0x80), ((byte)0x1F, (byte)0x07, (byte)0x84), ((byte)0x1F, (byte)0x04, (byte)0x86), ((byte)0x1F, (byte)0x00, (byte)0x85));
        exchange.Waits.Should().AllBeEquivalentTo(TimeSpan.FromMilliseconds(31));
    }

    [Fact]
    public async Task ReadStatusAsync_MouseNeverAnswers_ReturnsNullAfterThreeAttempts()
    {
        using FakeFeatureExchange exchange = new();
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status.Should().BeNull();
        exchange.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadStatusAsync_MouseStaysBusy_ReturnsNull()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(Reply("011F0000000200810201"), Reply("011F0000000200810201"), Reply("011F0000000200810201"));
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status.Should().BeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_SynapseHoldsTheLock_ReturnsNull()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(null, null, null);
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status.Should().BeNull();
    }

    [Fact]
    public async Task ReadStatusAsync_NoStageTable_ShowsTheCurrentDpiAsTheOnlyStage()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(
            Reply(Firmware21), Reply(Battery25), Reply(NotCharging), Reply("051F000000260486"), Reply("021F0000000704850106400640"), Reply(Polling1000));
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status?.DpiStages.Should().Equal(new DpiStage(1600, 1600));
        status?.ActiveDpiStage.Should().Be(0);
        exchange.Sent[4][9].Should().Be(0x01, "the V3 generation reads the current DPI with VARSTORE");
    }

    [Fact]
    public async Task ReadStatusAsync_ViperV3ProWireless_FallsBackToLegacyPollingWhenExtendedIsNotSupported()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(
            Reply(Firmware21), Reply(Battery25), Reply(NotCharging), Reply(Stages), Reply("051F0000000200C0"), Reply("021F00000001008502"));
        using RazerDriver driver = new(exchange, Model(0x00C1), NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status?.PollingRateHz.Should().Be(500);
        exchange.Sent.Select(report => report[8]).Should().EndWith([0xC0, 0x85]);
    }

    [Fact]
    public async Task ReadStatusAsync_WiredDeathAdderV2_SkipsTheBatteryAndUsesItsTransactionId()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(Reply("023F0000000200810201"), Reply(Stages), Reply(Polling1000));
        using RazerDriver driver = new(exchange, DeathAdderV2, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(CancellationToken.None);

        status?.Battery.Should().Be(new BatteryStatus(null, IsCharging: false));
        exchange.Sent.Select(report => report[2]).Should().AllBeEquivalentTo((byte)0x3F);
        exchange.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadStatusAsync_DeathAdderV2Pro_ReadsTheStagesOnTransactionIdFF()
    {
        using FakeFeatureExchange exchange = new();
        exchange.Reply(Reply(Firmware21), Reply(Battery25), Reply(NotCharging), Reply(Stages), Reply(Polling1000));
        using RazerDriver driver = new(exchange, DeathAdderV2ProReceiver, NoDelay);

        _ = await driver.ReadStatusAsync(CancellationToken.None);

        exchange.Sent.Select(report => report[2]).Should().Equal(0x3F, 0x3F, 0x3F, 0xFF, 0x3F);
    }

    [Fact]
    public async Task SetMethods_AnyWrite_IsRefusedWithoutSendingAnything()
    {
        using FakeFeatureExchange exchange = new();
        using RazerDriver driver = new(exchange, Model(0x00B7), NoDelay);
        CancellationToken none = CancellationToken.None;

        await driver.Invoking(mouse => mouse.SetSettingAsync(DeviceFeature.SleepTimeout, 60, none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetDpiStagesAsync([800], none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetPollingRateAsync(1000, none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetActiveDpiStageAsync(0, none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetActiveProfileAsync(1, none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetProfileNameAsync("A", none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        await driver.Invoking(mouse => mouse.SetButtonActionAsync(MouseButton.Back, default, none)).Should().ThrowExactlyAsync<CommandRejectedException>();
        exchange.Sent.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_EveryRazerModel_IsReadOnlyAndListedWithItsBrand()
    {
        IEnumerable<KnownDevice> razers = DeviceCatalog.All.Where(device => device.VendorId == RazerVendorId);

        razers.Should().HaveCount(10).And.OnlyContain(device => device.Support == DeviceSupport.ReadOnly && device.Name.StartsWith("Razer ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0x008A, 0x00)]
    [InlineData(0x00B6, 0x01)]
    public void Catalog_DpiStoreByte_MatchesTheHardwareTestedDriver(int productId, int expected)
    {
        Model((ushort)productId).DpiStore.Should().Be((byte)expected);
    }

    private static RazerModel Model(ushort productId) =>
        DeviceCatalog.RazerModelOf(productId) ?? throw new InvalidOperationException($"No Razer model {productId:X4} in the catalog.");

    // A 91-byte reply report: report ID 0, the frame, zero padding and its CRC.
    private static byte[] Reply(string frame)
    {
        byte[] report = new byte[RazerProtocol.ReportLength];
        Convert.FromHexString(frame).CopyTo(report, 1);
        report[RazerProtocol.CrcOffset] = RazerProtocol.Crc(report);
        return report;
    }

    private static DetectedDevice Device(ushort vendorId, ushort productId, params HidInterfaceInfo[] collections) =>
        new(vendorId, productId, "Razer test mouse", DeviceKind.Mouse, DeviceSupport.ReadOnly, [], collections);

    private static HidInterfaceInfo Collection(ushort productId, int interfaceNumber, ushort usagePage, ushort usage, int featureLength = 91, ushort vendorId = RazerVendorId) =>
        new($@"\\?\hid#vid_{vendorId:x4}&pid_{productId:x4}&mi_{interfaceNumber:x2}#{usagePage:x4}{usage:x4}", vendorId, productId, interfaceNumber, usagePage, usage, "Razer", featureLength);

    private sealed class FakeOpener : IHidOpener
    {
        public Collection<(HidInterfaceInfo Collection, string LockName)> Opened { get; } = [];

        public IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName)
        {
            Opened.Add((collection, lockName));
            return new FakeFeatureExchange();
        }

        public IHidTransport OpenFeature(HidInterfaceInfo collection) => throw new NotSupportedException("Razer opens only with zero access rights.");

        public IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections) => throw new NotSupportedException("Razer opens only with zero access rights.");
    }
}
