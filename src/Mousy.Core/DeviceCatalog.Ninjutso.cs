namespace Mousy.Core;

/// <summary>
/// Ninjutso Sora V2 mice and receivers (feature reports 5 and 4 on a vendor-defined collection, NinjutsoFamily). Ids:
/// OpenMouse mouse-protocol src/ninjutso/index.ts lines 2-8 (commit 69cc6b9) and the NinjaForce WebHID panel's device
/// filter (www.ninjaforce.co _nuxt/CaGpxWb-.js, read 2026-12-19). Left out: the mouse on its cable (AE11-AE16), whose only
/// known descriptor (OpenMouse src/drivers/ninjutso/hid.test.ts) puts its config collection on usage page 0x00FF, not
/// vendor-defined. The Sora V3 (vendor 0x093A) speaks another protocol and is outside the top 100.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort NinjutsoVendorId = 0x1915;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] NinjutsoMice =>
    [
        Ninjutso(0xAE1C, "Ninjutso Sora V2 receiver", "1K receiver"),
        Ninjutso(0xAE8C, "Ninjutso Sora V2 8K receiver", "8K receiver"),
        Ninjutso(0xAE8A, "Ninjutso Sora V2 8K receiver", "8K receiver"),
    ];

    private static KnownDevice Ninjutso(ushort productId, string name, string connection) =>
        new(NinjutsoVendorId, productId, name, DeviceKind.Mouse, connection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.MotionSync, FeatureState.NotValidated),

            // Report 4 command 7 writes the macro table (NinjaForce BiYPX5p0.js).
            new(DeviceFeature.Macros, FeatureState.Blocked),
        ]);
}
