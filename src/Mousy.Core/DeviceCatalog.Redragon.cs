namespace Mousy.Core;

/// <summary>
/// Redragon mice on Holtek's RDCfg firmware (feature report 2 on usage page FFA0, RedragonFamily). Ids: OpenMouse
/// mouse-protocol src/redragon/m612.ts line 26 and m908.ts line 36 (commit 69cc6b9); usb.ids lists 04D9:FC4D. Only models
/// whose DPI codec OpenMouse confirmed on hardware; the M602 (04D9:FC38) has no known codec (docs/protocols/redragon.md).
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort HoltekVendorId = 0x04D9;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] RedragonMice =>
    [
        Redragon(0xFC61, "Redragon M612 Predator"),
        Redragon(0xFC4D, "Redragon M908 Impact"),
    ];

    private static KnownDevice Redragon(ushort productId, string name) =>
        new(HoltekVendorId, productId, name, DeviceKind.Mouse, WiredConnection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),

            // RDCfg macros are button-table values OpenMouse leaves undecoded (holtek.ts lines 228-234): never written.
            new(DeviceFeature.Macros, FeatureState.Blocked),
        ]);
}
