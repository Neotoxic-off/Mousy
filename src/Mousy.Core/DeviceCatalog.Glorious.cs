namespace Mousy.Core;

/// <summary>
/// Glorious mice on the SinoWealth protocol (feature reports 5 and 4 on usage page FF00, GloriousSinowealthFamily).
/// Id: libratbag data/devices/glorious-model-o-eternal.device (DeviceMatch usb:3794:a000, commit f77322f) and OpenMouse
/// mouse-protocol src/glorious-sinowealth/index.ts line 64 (commit 69cc6b9). Only the top-100 model is listed.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort GloriousVendorId = 0x3794;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] GloriousMice =>
    [
        new(GloriousVendorId, 0xA000, "Glorious Model O Eternal", DeviceKind.Mouse, WiredConnection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.Debounce, FeatureState.NotValidated),

            // Command 0x30 writes macros to flash (libratbag driver-sinowealth.c line 51).
            new(DeviceFeature.Macros, FeatureState.Blocked),
        ]),
    ];
}
