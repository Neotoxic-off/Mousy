namespace Mousy.Core;

/// <summary>
/// VAXEE mice and receivers (feature report 0x0E on usage page FF05, VaxeeFamily). Ids: VAXEE Control Center 3.6
/// api/paramter.js (DeviceProductId, DeviceNameObj, DeviceTypeObj "dongle") and OpenMouse mouse-protocol
/// src/vaxee/index.ts lines 15-30 (commit 69cc6b9). A mouse id is the mouse on its cable; its receiver reports that id as
/// the paired mouse. Only the ids OpenMouse tested on hardware (docs/vaxee-testing.md lines 13-60); the others wait for
/// proof (docs/protocols/vaxee.md section 5.1). Left out: lift-off distance, which the firmware gives only as low or high.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort VaxeeVendorId = 0x3057;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] VaxeeMice =>
    [
        Vaxee(0x1010, "VAXEE E1", WiredConnection),
        Vaxee(0x2001, "VAXEE 4K receiver (VXD02)", "4K/8K receiver"),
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
