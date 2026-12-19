namespace Mousy.Core;

/// <summary>
/// Finalmouse receivers and mice (xpanel framing on usage page FF00, FinalmouseFamily). Ids: OpenMouse mouse-protocol
/// src/finalmouse/index.ts lines 57-63 and drivers/finalmouse/hid.ts lines 65-79 (commit 69cc6b9); linux-hardware.org
/// lists 361D:0100. Left out: the Ultralight X on its cable (0x0102), which OpenMouse's driver does not claim.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort FinalmouseVendorId = 0x361D;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] FinalmouseMice =>
    [
        new(FinalmouseVendorId, 0x0100, "Finalmouse UltralightX", DeviceKind.Mouse, "8K receiver",
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.LiftOffDistance, FeatureState.NotValidated),
            new(DeviceFeature.MotionSync, FeatureState.NotValidated),
        ]),

        // PerfectPolling has no rate to choose, and Motion Sync is not a user setting on this model.
        StarlightX(0x0300, "Receiver"),
        StarlightX(0x0301, "Receiver"),
        StarlightX(0x0310, WiredConnection),
        StarlightX(0x0311, WiredConnection),
    ];

    private static KnownDevice StarlightX(ushort productId, string connection) =>
        new(FinalmouseVendorId, productId, "Finalmouse Starlight X", DeviceKind.Mouse, connection, [new(DeviceFeature.DpiStages, FeatureState.NotValidated)]);
}
