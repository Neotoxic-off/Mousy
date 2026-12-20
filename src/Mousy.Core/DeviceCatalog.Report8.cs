using Mousy.Core.Protocols.Report8;

namespace Mousy.Core;

/// <summary>
/// The report-8 flash mice with hardware proof (Report8Family; docs/protocols/report8-flash.md section 6). Proof, OpenMouse
/// mouse-protocol commit 69cc6b9d: VXE R1 SE+ cable 3554:F58F, src/drivers/atk/products.ts line 89 (verified) and
/// hid.ts lines 2278-2281; its receiver 3554:F58E, docs/atk-testing.md lines 342-352 (hardware probes on report 0x08);
/// G-Wolves receiver 33E4:3854, src/drivers/gwolves/products.ts line 64 (verified). Pulsar and the Hati-S Plus wait for
/// proof in section 6.1. Left out: GravaStar (ids known, not which model has which, and vendor 0x3554 reads as VXE here).
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort PulsarVendorId = 0x3710;

    // CompX's shared vendor id; in this catalog only VXE mice use it.
    private const ushort VxeVendorId = 0x3554;
    private const ushort GWolvesVendorId = 0x33E4;

    // Members below are expression-bodied, not fields: All reads them, and the field initializers of the files of a
    // partial class run in no set order.
    private static (KnownDevice Device, Report8Model Model)[] Report8Models =>
    [
        Report8(VxeVendorId, 0xF58F, "VXE Dragonfly R1 SE+", WiredConnection, VxeR1SeModel),
        Report8(VxeVendorId, 0xF58E, "VXE Dragonfly R1 SE+", "Receiver", VxeR1SeModel),
        Report8(GWolvesVendorId, 0x3854, "G-Wolves 8K receiver", "8K receiver, shared by the XVI:0 models", GWolvesModel),
    ];

    private static IEnumerable<KnownDevice> Report8Mice => Report8Models.Select(model => model.Device);

    // ATK_SENSORS.PAW3395SE and ATK_VXE_R1_POLLING_RATES (src/atk/index.ts lines 52 and 329).
    private static Report8Model VxeR1SeModel =>
        new(new MouseLimits(200, 18000, 50, [250, 500, 1000]), Report8DpiFormat.Paw3395Se);

    // The G-Wolves driver caps DPI at 26,000 until a unit is verified (src/drivers/gwolves/hid.ts getDpiOptions).
    private static Report8Model GWolvesModel =>
        new(new MouseLimits(50, 26000, 50, [125, 250, 500, 1000, 2000, 4000, 8000]), Report8DpiFormat.FiftyStep);

    // Every setting is a flash write (command 0x07): read-only, and macros stay blocked.
    private static IReadOnlyList<FeatureSupport> Report8Features =>
    [
        new(DeviceFeature.DpiStages, FeatureState.NotValidated),
        new(DeviceFeature.PollingRate, FeatureState.NotValidated),
        new(DeviceFeature.LiftOffDistance, FeatureState.NotValidated),
        new(DeviceFeature.Debounce, FeatureState.NotValidated),
        new(DeviceFeature.MotionSync, FeatureState.NotValidated),
        new(DeviceFeature.Macros, FeatureState.Blocked),
    ];

    /// <summary>The limits and DPI format of a report-8 model; null for any other device.</summary>
    internal static Report8Model? Report8ModelOf(ushort vendorId, ushort productId) =>
        Report8Models.Where(model => model.Device.VendorId == vendorId && model.Device.ProductId == productId)
            .Select(model => model.Model)
            .FirstOrDefault();

    private static (KnownDevice Device, Report8Model Model) Report8(ushort vendorId, ushort productId, string name, string connection, Report8Model model) =>
        (new(vendorId, productId, name, DeviceKind.Mouse, connection, Report8Features), model);
}
