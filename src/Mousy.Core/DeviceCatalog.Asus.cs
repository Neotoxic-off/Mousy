using Mousy.Core.Protocols.Asus;

namespace Mousy.Core;

/// <summary>
/// ASUS ROG and TUF mice (report 0 on usage page FF01, AsusFamily). Ids and layouts: OpenMouse mouse-protocol
/// src/asus/devices.ts lines 120-257 (commit 69cc6b9) first, then libratbag data/devices/asus-*.device (commit f77322f).
/// Left out: the ROG Omni receiver (0x1ACE) and the Strix Impact III Wireless (0x1AD7), which carry the mouse on report 3;
/// the Harpe Ace Mini's 0x1B65, an Omni pair-list id rather than a USB id; every model with no published id.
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
        private const string Receiver = "Receiver";

        // libratbag lists both ids of these wireless models without saying which one is the cable.
        private const string WiredOrReceiver = "Wired or receiver";

        // libratbag's raw * 50 + 50, doubled under its DOUBLE_DPI quirk (asus.c lines 351-404); OpenMouse gives the step.
        private const int Unit50 = 50;
        private const int Unit100 = 100;

        // shortcut: 2000-8000 Hz need the polling booster, which Mousy does not read; list them once a booster read exists.
        private static readonly int[] Rates = [125, 250, 500, 1000];

        private static readonly MouseLimits HarpeAceAimLabLimits = new(50, 36_000, 50, Rates);

        public static IReadOnlyList<AsusModel> Models { get; } =
        [
            // OpenMouse devices.ts (G-Helper and libratbag data; the Gladius II and Harpe Ace Mini verified on hardware).
            new(0x1845, "ASUS ROG Gladius II", WiredConnection, 2, Unit100, new(100, 12_000, 100, Rates)),

            // OpenMouse borrows the TUF Gaming M5's layout for it: no public DPI data (devices.ts lines 23-25).
            new(0x18DD, "ASUS ROG Gladius II Core", WiredConnection, 2, Unit100, new(100, 6_200, 100, Rates)),
            new(0x1898, "ASUS TUF Gaming M5", WiredConnection, 2, Unit100, new(100, 6_200, 100, Rates)),
            new(0x1910, "ASUS TUF Gaming M3", WiredConnection, 4, Unit100, new(100, 7_000, 100, Rates)),
            new(0x1A88, "ASUS ROG Strix Impact III", WiredConnection, 4, Unit50, new(100, 12_000, 50, Rates)) { HasDebounce = false },
            HarpeAceAimLab(0x1A92, "ASUS ROG Harpe Ace Aim Lab Edition", WiredConnection),
            HarpeAceAimLab(0x1A94, "ASUS ROG Harpe Ace Aim Lab Edition", Receiver),
            HarpeAceAimLab(0x1A70, "ASUS ROG Gladius III Wireless AimPoint", WiredConnection),
            HarpeAceAimLab(0x1A72, "ASUS ROG Gladius III Wireless AimPoint", Receiver),
            new(0x1B63, "ASUS ROG Harpe Ace Mini", WiredConnection, 4, Unit50, new(50, 42_000, 50, Rates))
            {
                HasSeparateXyDpi = true, HasDebounce = false, HasBattery = true, HasPowerSettings = true, HasFirmwareInProfile = true,
            },

            // libratbag data/devices only: Dpis, DpiRange and quirks of each .device file.
            new(0x1816, "ASUS ROG GX860 Buzzard", WiredConnection, 2, Unit50, new(100, 8_200, 100, Rates)),
            new(0x1846, "ASUS ROG Pugio", WiredConnection, 2, Unit50, new(100, 7_200, 100, Rates)),
            new(0x1847, "ASUS ROG Strix Impact", WiredConnection, 2, Unit50, new(100, 5_000, 100, Rates)),
            new(0x1877, "ASUS ROG Gladius II Origin", WiredConnection, 2, Unit100, new(100, 12_000, 100, Rates)),
            new(0x18CD, "ASUS ROG Gladius II Origin PNK LTD", WiredConnection, 2, Unit100, new(100, 12_000, 100, Rates)),
            new(0x18B4, "ASUS ROG Strix Carry", Receiver, 2, Unit50, new(100, 7_200, 100, Rates)),
            new(0x18E1, "ASUS ROG Strix Impact II", WiredConnection, 4, Unit50, new(200, 6_200, 100, Rates)),
            new(0x1947, "ASUS ROG Strix Impact II Wireless", WiredOrReceiver, 4, Unit50, new(100, 16_000, 100, Rates)),
            new(0x1949, "ASUS ROG Strix Impact II Wireless", WiredOrReceiver, 4, Unit50, new(100, 16_000, 100, Rates)),
            new(0x1958, "ASUS ROG Chakram Core", WiredConnection, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x18E3, "ASUS ROG Chakram", WiredOrReceiver, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x18E5, "ASUS ROG Chakram", WiredOrReceiver, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x1A18, "ASUS ROG Chakram X", WiredOrReceiver, 4, Unit50, new(100, 36_000, 100, Rates)),
            new(0x1A1A, "ASUS ROG Chakram X", WiredOrReceiver, 4, Unit50, new(100, 36_000, 100, Rates)),
            new(0x195C, "ASUS ROG Keris", WiredConnection, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x195E, "ASUS ROG Keris Wireless", WiredOrReceiver, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x1960, "ASUS ROG Keris Wireless", WiredOrReceiver, 4, Unit100, new(100, 16_000, 100, Rates)),
            new(0x1A66, "ASUS ROG Keris Wireless AimPoint", WiredOrReceiver, 4, Unit50, new(100, 36_000, 50, Rates)),
            new(0x1A68, "ASUS ROG Keris Wireless AimPoint", WiredOrReceiver, 4, Unit50, new(100, 36_000, 50, Rates)),
            new(0x1977, "ASUS ROG Spatha X", WiredOrReceiver, 4, Unit50, new(100, 19_000, 50, Rates)),
            new(0x1979, "ASUS ROG Spatha X", WiredOrReceiver, 4, Unit50, new(100, 19_000, 50, Rates)),
            new(0x1A03, "ASUS TUF Gaming M4 Air", WiredConnection, 4, Unit50, new(100, 16_000, 100, Rates)),
            new(0x1A9B, "ASUS TUF Gaming M3 Gen II", WiredConnection, 4, Unit50, new(100, 8_000, 100, Rates)),
            new(0x1C56, "ASUS TUF Gaming Mini Wireless Miku", WiredOrReceiver, 4, Unit50, new(100, 12_000, 100, Rates)) { HasSeparateXyDpi = true },
            new(0x1C57, "ASUS TUF Gaming Mini Wireless Miku", WiredOrReceiver, 4, Unit50, new(100, 12_000, 100, Rates)) { HasSeparateXyDpi = true },
        ];

        private static AsusModel HarpeAceAimLab(ushort productId, string name, string connection) =>
            new(productId, name, connection, 4, Unit50, HarpeAceAimLabLimits) { HasSeparateXyDpi = true, HasBattery = true };
    }
}
