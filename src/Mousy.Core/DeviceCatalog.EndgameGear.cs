namespace Mousy.Core;

/// <summary>
/// Endgame Gear mice on the OP1 8K config protocol (feature reports 0xA1 / 0xA0 on usage page FF01, EndgameOp1Family).
/// Empty: no OP1 8K model has a hardware proof yet; the OP1 8K v2 (0x1978) waits in docs/protocols/endgame-op1.md
/// section 2.1.
/// </summary>
public static partial class DeviceCatalog
{
    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] EndgameGearMice => [];
}
