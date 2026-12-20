using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

// Lamzu and other ODM models on the WLMOUSE (CompX) protocol: OpenMouse src/lamzu/index.ts.
public sealed class CompxModelsTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    [Theory]
    [InlineData(0x37B0, 0x0009, "Lamzu Inca", 30000, new[] { 125, 250, 500, 1000 })]
    [InlineData(0x37B0, 0x0010, "Lamzu Inca", 30000, new[] { 500, 1000, 2000, 4000, 8000 })]
    [InlineData(0x373E, 0x0046, "Attack Shark R5 Ultra", 42000, new[] { 125, 250, 500, 1000 })]
    [InlineData(0x373E, 0x0047, "Attack Shark R5 Ultra", 42000, new[] { 125, 250, 500, 1000, 2000, 4000, 8000 })]
    [InlineData(0x373E, 0x0066, "Vancer Akitsu Medium 3950", 30000, new[] { 500, 1000 })]
    public void CompxLimitsOf_CompxModel_IsItsOpenMouseRatesAndDpiCeiling(int vendorId, int productId, string name, int maxDpi, int[] rates)
    {
        MouseLimits? limits = DeviceCatalog.CompxLimitsOf((ushort)vendorId, (ushort)productId);

        DeviceCatalog.Find((ushort)vendorId, (ushort)productId)?.Name.Should().Be(name);
        limits.Should().Be(new MouseLimits(50, maxDpi, 50, rates));
    }

    [Fact]
    public async Task SetPollingRateAsync_RateAboveTheModelCap_ThrowsAndSendsNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        MouseLimits oneK = new MouseLimits(50, 30000, 50, [125, 250, 500, 1000]);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay, oneK);

        Func<Task> act = () => driver.SetPollingRateAsync(8000, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0x36A7, 0xA866)]
    [InlineData(0x373E, 0x006A)]
    [InlineData(0x373E, 0x0033)]
    [InlineData(0x37B0, 0x000A)]
    public void CompxLimitsOf_WlMouseOtherBrandOrBootloaderId_IsNull(int vendorId, int productId)
    {
        DeviceCatalog.CompxLimitsOf((ushort)vendorId, (ushort)productId).Should().BeNull();
    }

    // Ids waiting for hardware proof (docs/protocols/wlmouse.md section 8) are not claimed.
    [Theory]
    [InlineData(0x36A7, 0xA882)] // WLMOUSE 1K receiver
    [InlineData(0x36A7, 0xA864)] // WLMOUSE Huan
    [InlineData(0x36A7, 0xA883)] // WLMOUSE Beast X 8K receiver
    [InlineData(0x373E, 0x001C)] // Lamzu Maya X
    [InlineData(0x373E, 0x006B)] // CRDRAKO KO-ONE receiver
    [InlineData(0x37B0, 0x000F)] // Inca 1K receiver, vendor table only
    [InlineData(0x37B0, 0x0030)] // Thorn V2 (54H20)
    [InlineData(0x373E, 0x0009)] // Vancer Akitsu 3395
    public void Find_IdWaitingForProof_IsNullWithNoLimits(int vendorId, int productId)
    {
        DeviceCatalog.Find((ushort)vendorId, (ushort)productId).Should().BeNull();
        DeviceCatalog.CompxLimitsOf((ushort)vendorId, (ushort)productId).Should().BeNull();
    }

    [Fact]
    public void Catalog_EveryCompxOdmModel_IsReadOnlyWithMacrosBlockedAndNoWlMouseOnlyFeature()
    {
        DeviceCatalog.All.Where(device => device.VendorId is 0x373E or 0x37B0).Should().HaveCount(7).And.AllSatisfy(device =>
        {
            device.Support.Should().Be(DeviceSupport.ReadOnly);
            device.Features.Should().Contain(new FeatureSupport(DeviceFeature.Macros, FeatureState.Blocked));
            device.Features.Select(feature => feature.Feature).Should().NotIntersectWith(
                [DeviceFeature.TurboMode, DeviceFeature.AngleTuning, DeviceFeature.Profiles, DeviceFeature.ButtonRemap, DeviceFeature.ReceiverScreen]);
        });
    }

    [Fact]
    public async Task ReadStatusAsync_LamzuFeatures_ReadsOnlyListedSettingsAndReportsModelLimits()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(LamzuReplies);
        MouseLimits limits = DeviceCatalog.CompxLimitsOf(0x373E, 0x0046) ?? throw new InvalidOperationException("R5 Ultra limits missing.");
        HashSet<DeviceFeature> listed = [.. (DeviceCatalog.Find(0x373E, 0x0046)?.Features ?? []).Select(feature => feature.Feature)];
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: false, NoDelay, limits, listed);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().NotBeNull();
        status!.Limits.MaxDpi.Should().Be(42000);
        status.Settings.Select(setting => setting.Feature).Should().Equal(
            DeviceFeature.LiftOffDistance, DeviceFeature.Debounce, DeviceFeature.MotionSync, DeviceFeature.RippleControl, DeviceFeature.HyperMode, DeviceFeature.SleepTimeout);
        status.Profiles.Should().BeNull();
        status.Buttons.Should().BeEmpty();
        transport.Sent.Should().HaveCount(LamzuReplies.Length);
    }

    [Theory]
    [InlineData(40000, 50000)]
    [InlineData(30000, 30000)]
    public void RequireValidDpi_WithinTheModelCeiling_Passes(int dpi, int maxDpi)
    {
        Action act = () => WlMouseProtocol.RequireValidDpi(dpi, new MouseLimits(50, maxDpi, 50, [1000]));

        act.Should().NotThrow();
    }

    [Theory]
    [InlineData(40000, 30000)]
    [InlineData(25, 30000)]
    [InlineData(1025, 30000)]
    public void RequireValidDpi_OutsideTheModelLimits_Throws(int dpi, int maxDpi)
    {
        Action act = () => WlMouseProtocol.RequireValidDpi(dpi, new MouseLimits(50, maxDpi, 50, [1000]));

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    // Firmware, battery, profile, DPI table, active stage, polling, then the Lamzu settings in WlMouseProtocol.Settings
    // order (angle snapping unsupported); no turbo, angle tuning, button combination, profile or button reads.
    private static byte[][] LamzuReplies =>
        [
            Hex("00" + "A1000210" + "0081" + "00000102"),
            Hex("00" + "A1000202" + "0083" + "0055"),
            Hex("00" + "A1000201" + "0085" + "01"),
            Hex("00" + "A100020A" + "0181" + "0102" + "03200320" + "06400640"),
            Hex("00" + "A1000202" + "0182" + "0101"),
            Hex("00" + "A1000202" + "0180" + "0110"),
            Hex("00" + "A1000203" + "0188" + "018700"),
            Hex("00" + "A1000202" + "0088" + "0104"),
            Hex("00" + "A1000202" + "0189" + "0101"),
            Hex("00" + "A2000200" + "0184"),
            Hex("00" + "A1000202" + "018A" + "0100"),
            Hex("00" + "A1000202" + "018B" + "0101"),
            Hex("00" + "A1000203" + "0087" + "01FFFF"),
        ];

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
