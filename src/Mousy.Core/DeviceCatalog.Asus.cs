using Mousy.Core.Protocols.Asus;

namespace Mousy.Core;

/// <summary>
/// ASUS ROG and TUF mice (report 0 on usage page FF01, AsusFamily). Ids and layouts: OpenMouse mouse-protocol
/// src/asus/devices.ts (commit 69cc6b9), only its `verified: true` entries. Left out: every model with no hardware proof
/// (docs/protocols/asus.md, waiting for proof); the ROG Omni receiver (0x1ACE) and the Strix Impact III Wireless (0x1AD7),
/// which carry the mouse on report 3; the Harpe Ace Mini's 0x1B65, an Omni pair-list id rather than a USB id.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort AsusVendorId = 0x0B05;

    private static IEnumerable<KnownDevice> AsusMice =>
        AsusTable.Models.Select(model => new KnownDevice(AsusVendorId, model.ProductId, model.Name, DeviceKind.Mouse, model.Connection, AsusFeatures(model)));

    /// <summary>Null for a product id outside the table: its settings layout is unknown, so it is never sent anything.</summary>
    internal static AsusModel? AsusModelOf(ushort productId) => AsusTable.Models.FirstOrDefault(model => model.ProductId == productId);

    private static List<FeatureSupport> AsusFeatures(AsusModel model)
    {
        List<FeatureSupport> features = [new(DeviceFeature.DpiStages, FeatureState.NotValidated), new(DeviceFeature.PollingRate, FeatureState.NotValidated)];
        if (model.HasDebounce)
        {
            features.Add(new(DeviceFeature.Debounce, FeatureState.NotValidated));
        }

        features.Add(new(DeviceFeature.AngleSnapping, FeatureState.NotValidated));
        if (model.HasPowerSettings)
        {
            features.Add(new(DeviceFeature.SleepTimeout, FeatureState.NotValidated));
        }

        return features;
    }

    // A nested class is initialized on first use, so the table is ready whatever order the partial files initialize in.
    private static class AsusTable
    {
        // libratbag's raw * 50 + 50, doubled under its DOUBLE_DPI quirk (asus.c lines 351-404); OpenMouse gives the step.
        private const int Unit50 = 50;
        private const int Unit100 = 100;

        // shortcut: 2000-8000 Hz need the polling booster, which Mousy does not read; list them once a booster read exists.
        private static readonly int[] Rates = [125, 250, 500, 1000];

        public static IReadOnlyList<AsusModel> Models { get; } =
        [
            // Only the models OpenMouse verified on hardware (devices.ts lines 176-191 and 249-255); the rest wait in the doc.
            new(0x1845, "ASUS ROG Gladius II", WiredConnection, 2, Unit100, new(100, 12_000, 100, Rates)),
            new(0x1B63, "ASUS ROG Harpe Ace Mini", WiredConnection, 4, Unit50, new(50, 42_000, 50, Rates))
            {
                HasSeparateXyDpi = true, HasDebounce = false, HasBattery = true, HasPowerSettings = true, HasFirmwareInProfile = true,
            },
        ];
    }
}
