namespace Mousy.Core;

/// <summary>
/// Ninjutso Sora V2 mice and receivers (feature reports 5 and 4 on a vendor-defined collection, NinjutsoFamily). Ids:
/// OpenMouse mouse-protocol src/ninjutso/index.ts lines 2-8 (commit 69cc6b9) and the NinjaForce WebHID panel's device
/// filter (www.ninjaforce.co _nuxt/CaGpxWb-.js, read 2026-12-19). Left out: the mouse on its cable (AE11-AE16), whose only
/// known descriptor (OpenMouse src/drivers/ninjutso/hid.test.ts) puts its config collection on usage page 0x00FF, not
/// vendor-defined. The Sora V3 (vendor 0x093A) speaks another protocol and is outside the top 100. Empty: OpenMouse marks
/// every Sora V2 id `verified: false` and no capture exists, so the receivers wait for proof (docs/protocols/ninjutso.md
/// section 5.1).
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort NinjutsoVendorId = 0x1915;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] NinjutsoMice => [];
}
