namespace Mousy.Core;

/// <summary>
/// Endgame Gear mice on the OP1 8K config protocol (feature reports 0xA1 / 0xA0 on usage page FF01, EndgameOp1Family).
/// Id: OpenMouse mouse-protocol src/endgame-gear/op1.ts lines 186-198 (commit 69cc6b9) and
/// johanneszab/endgame-op1w re/PROTOCOL.md section 9 (commit 8b43440). Only the top-100 model is listed.
/// </summary>
public static partial class DeviceCatalog
{
    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] EndgameGearMice =>
    [
        new(EndgameGearVendorId, 0x1978, "Endgame Gear OP1 8K v2", DeviceKind.Mouse, WiredConnection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
            new(DeviceFeature.LiftOffDistance, FeatureState.NotValidated),
            new(DeviceFeature.MotionSync, FeatureState.NotValidated),
        ]),
    ];
}
