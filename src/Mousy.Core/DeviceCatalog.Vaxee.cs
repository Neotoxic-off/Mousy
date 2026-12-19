namespace Mousy.Core;

/// <summary>
/// VAXEE mice and receivers (feature report 0x0E on usage page FF05, VaxeeFamily). Ids: VAXEE Control Center 3.6
/// api/paramter.js (DeviceProductId, DeviceNameObj, DeviceTypeObj "dongle") and OpenMouse mouse-protocol
/// src/vaxee/index.ts lines 15-30 (commit 69cc6b9). A mouse id is the mouse on its cable; its receiver reports that id as
/// the paired mouse. Left out: lift-off distance, which the firmware gives only as low or high, with no distance.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort VaxeeVendorId = 0x3057;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] VaxeeMice =>
    [
        Vaxee(0x1010, "VAXEE E1", WiredConnection),
        Vaxee(0x1012, "VAXEE XE V2", WiredConnection),
        Vaxee(0x1004, "VAXEE NP-01S", WiredConnection),
        Vaxee(0x1014, "VAXEE NP-01S V3", WiredConnection),
        Vaxee(0x1003, "VAXEE XE", WiredConnection),
        Vaxee(0x1005, "VAXEE Outset AX", WiredConnection),
        Vaxee(0x1015, "VAXEE NP-01 Ergo", WiredConnection),
        Vaxee(0x1006, "VAXEE NP-01", WiredConnection),
        Vaxee(0x0005, "VAXEE receiver", "1K receiver"),
        Vaxee(0x1001, "VAXEE receiver", "1K receiver"),
        Vaxee(0x1002, "VAXEE 4K receiver", "4K receiver"),
        Vaxee(0x2001, "VAXEE 4K receiver (VXD02)", "4K/8K receiver"),
        Vaxee(0x2002, "VAXEE 8K receiver", "8K receiver"),
    ];

    private static KnownDevice Vaxee(ushort productId, string name, string connection) =>
        new(VaxeeVendorId, productId, name, DeviceKind.Mouse, connection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.Debounce, FeatureState.NotValidated),
            new(DeviceFeature.MotionSync, FeatureState.NotValidated),
        ]);
}
