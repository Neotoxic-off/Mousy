using Mousy.Core.Protocols.Report8;

namespace Mousy.Core;

/// <summary>
/// The top-100 report-8 flash mice with a confirmed USB id (Report8Family; docs/protocols/report8-flash.md section 6).
/// Ids: Pulsar 3710:3414 and 3710:5406 from linux-hardware.org (product strings "Pulsar X2 CrazyLight" and "Pulsar 8Kdx
/// Dongle"); VXE 3554:F58E and F58F from OpenMouse src/drivers/atk/hid.ts lines 88-89; G-Wolves 33E4:5418, 5419 and 3854
/// from OpenMouse src/drivers/gwolves/products.ts lines 64 and 77-81 (commit 69cc6b9d). Left out: GravaStar (ids known,
/// not which model has which, and vendor 0x3554 already reads as VXE here), Pulsar rows with only a firmware model id.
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
        Report8(PulsarVendorId, 0x3414, "Pulsar X2 CrazyLight", WiredConnection, PulsarModel),
        Report8(PulsarVendorId, 0x5406, "Pulsar X2 CrazyLight", "8K receiver (8Kdx Dongle)", PulsarModel),
        Report8(VxeVendorId, 0xF58F, "VXE Dragonfly R1 SE+", WiredConnection, VxeR1SeModel),
        Report8(VxeVendorId, 0xF58E, "VXE Dragonfly R1 SE+", "Receiver", VxeR1SeModel),
        Report8(GWolvesVendorId, 0x5418, "G-Wolves Hati-S Plus", WiredConnection, GWolvesModel),
        Report8(GWolvesVendorId, 0x5419, "G-Wolves Hati-S Plus", WiredConnection, GWolvesModel),
        Report8(GWolvesVendorId, 0x3854, "G-Wolves 8K receiver", "8K receiver, shared by the XVI:0 models", GWolvesModel),
    ];

    private static IEnumerable<KnownDevice> Report8Mice => Report8Models.Select(model => model.Device);

    // pulsarDpiOptions and PULSAR_POLLING_RATES (src/pulsar/index.ts, src/drivers/pulsar/pulsar-hid.ts line 51).
    private static Report8Model PulsarModel =>
        new(new MouseLimits(10, 32000, 10, [125, 250, 500, 1000, 2000, 4000, 8000]), Report8DpiFormat.TenStep);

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
