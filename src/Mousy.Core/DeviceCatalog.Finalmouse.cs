namespace Mousy.Core;

/// <summary>
/// Finalmouse receivers and mice (xpanel framing on usage page FF00, FinalmouseFamily). Ids: OpenMouse mouse-protocol
/// src/finalmouse/index.ts lines 57-63 and drivers/finalmouse/hid.ts lines 65-79 (commit 69cc6b9); linux-hardware.org
/// lists 361D:0100. Empty: OpenMouse records no hardware test of any Finalmouse id (docs/finalmouse-testing.md is a
/// checklist; the Starlight X is marked unverified), so every id waits for proof (docs/protocols/finalmouse.md section 5.1).
/// FinalmouseProtocol.Models keeps the codec of each id; without a catalog row no driver is ever built (MouseDrivers).
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort FinalmouseVendorId = 0x361D;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] FinalmouseMice => [];
}
