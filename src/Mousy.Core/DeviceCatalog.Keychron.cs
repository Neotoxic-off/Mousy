using Mousy.Core.Protocols.Keychron;

namespace Mousy.Core;

/// <summary>
/// Keychron mice on their cable (Launcher's "8k" protocol on usage page FFC1, KeychronFamily). Ids: OpenMouse
/// mouse-protocol src/keychron/index.ts lines 63-119 (commit 69cc6b9), from Keychron Launcher's per-model configs; only
/// the M6 (D060) was checked on hardware by OpenMouse. Left out (docs/protocols/keychron-mice.md): Link receivers (shared
/// with keyboards), the 4K and 8K Nordic families (another protocol), the Nape Pro (VIA on FF60, the keyboards' page).
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort KeychronVendorId = 0x3434;

    // Expression-bodied, not a field: All reads it, and partial-class field initializers run in no set order.
    private static KnownDevice[] KeychronMice =>
    [
        .. KeychronProtocol.Models.Select(pair => new KnownDevice(KeychronVendorId, pair.Key, pair.Value.Name, DeviceKind.Mouse, WiredConnection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
        ])),
    ];
}
