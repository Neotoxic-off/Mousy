using Mousy.Core.Protocols.Razer;

namespace Mousy.Core;

public static partial class DeviceCatalog
{
    internal const ushort RazerVendorId = 0x1532;

    private static IEnumerable<KnownDevice> RazerMice =>
        RazerTable.Models.Select(model => new KnownDevice(RazerVendorId, model.ProductId, model.Name, DeviceKind.Mouse, model.Connection, RazerTable.Features));

    /// <summary>Null for a product id outside the table: its transaction id is unknown, so it is never sent anything.</summary>
    internal static RazerModel? RazerModelOf(ushort productId) => RazerTable.Models.FirstOrDefault(model => model.ProductId == productId);

    // A nested class is initialized on first use, so the table is ready whatever order the partial files initialize in.
    private static class RazerTable
    {
        private const string Receiver = "HyperSpeed receiver";
        private const byte Id1F = 0x1F;
        private const byte Id3F = 0x3F;
        private const byte IdFF = 0xFF;
        private const byte NoStore = 0x00;

        // openrazer's waits between request and reply (razermouse_driver.h:138-141).
        private static readonly TimeSpan ShortWait = TimeSpan.FromMicroseconds(600);
        private static readonly TimeSpan NewReceiverWait = TimeSpan.FromMilliseconds(31);
        private static readonly TimeSpan ViperReceiverWait = TimeSpan.FromMicroseconds(59_900);
        private static readonly TimeSpan AtherisWait = TimeSpan.FromMilliseconds(400);

        private static readonly int[] Rates1K = [125, 250, 500, 1000];
        private static readonly int[] Rates8K = [125, 250, 500, 1000, 2000, 4000, 8000];

        // Read-only: no Razer is validated on real hardware yet (.chef.md, Razer exception).
        public static readonly IReadOnlyList<FeatureSupport> Features =
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
        ];

        /// <summary>
        /// The Razer rows of docs/protocols/top-100-mice.md that docs/protocols/razer.md section 7 covers (ids, transaction
        /// id, polling, max DPI, battery, waits from openrazer and OpenMouse). Left out, no audited transaction id: Viper V4
        /// Pro, Viper Ultimate, DeathAdder Essential, DeathAdder Elite, Naga V3 Pro; Orochi V2 Bluetooth is not USB.
        /// </summary>
        public static readonly IReadOnlyList<RazerModel> Models =
        [
            new(0x0084, "Razer DeathAdder V2", WiredConnection, Id3F, 20_000, Rates1K, ShortWait, RazerBattery.None) { DpiStore = NoStore },
            new(0x007C, "Razer DeathAdder V2 Pro", WiredConnection, Id3F, 20_000, Rates1K, ViperReceiverWait, RazerBattery.LevelAndCharging) { DpiStagesTransactionId = IdFF },
            new(0x007D, "Razer DeathAdder V2 Pro", Receiver, Id3F, 20_000, Rates1K, ViperReceiverWait, RazerBattery.LevelAndCharging) { DpiStagesTransactionId = IdFF },
            new(0x00B2, "Razer DeathAdder V3", WiredConnection, Id1F, 30_000, Rates8K, ShortWait, RazerBattery.None) { PrefersExtendedPolling = true },

            // Max DPI 30000 as OpenMouse, verified on this mouse (openrazer says 35000).
            new(0x00B6, "Razer DeathAdder V3 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00B7, "Razer DeathAdder V3 Pro", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00C2, "Razer DeathAdder V3 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00C3, "Razer DeathAdder V3 Pro", Receiver, Id1F, 30_000, Rates8K, NewReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x00C4, "Razer DeathAdder V3 HyperSpeed", WiredConnection, Id1F, 26_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00C5, "Razer DeathAdder V3 HyperSpeed", Receiver, Id1F, 26_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00BE, "Razer DeathAdder V4 Pro", WiredConnection, Id1F, 45_000, Rates8K, NewReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x00BF, "Razer DeathAdder V4 Pro", Receiver, Id1F, 45_000, Rates8K, NewReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },

            new(0x008A, "Razer Viper Mini", WiredConnection, IdFF, 8_500, Rates1K, ShortWait, RazerBattery.None),
            new(0x009E, "Razer Viper Mini Signature Edition", WiredConnection, Id1F, 30_000, Rates1K, ViperReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x009F, "Razer Viper Mini Signature Edition", Receiver, Id1F, 30_000, Rates8K, ViperReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x00A5, "Razer Viper V2 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),

            // openrazer reads legacy polling here, OpenMouse (verified) the extended one: the driver tries both.
            new(0x00A6, "Razer Viper V2 Pro", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x00B8, "Razer Viper V3 HyperSpeed", Receiver, Id1F, 30_000, Rates1K, ViperReceiverWait, RazerBattery.Level),
            new(0x00C0, "Razer Viper V3 Pro", WiredConnection, Id1F, 35_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00C1, "Razer Viper V3 Pro", Receiver, Id1F, 35_000, Rates8K, ViperReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },

            new(0x0099, "Razer Basilisk V3", WiredConnection, Id1F, 26_000, Rates1K, ShortWait, RazerBattery.None)
            {
                Control = RazerControlCollection.Consumer,
                DpiStagesTransactionId = IdFF,
            },
            new(0x00CB, "Razer Basilisk V3 35K", WiredConnection, Id1F, 35_000, Rates1K, ShortWait, RazerBattery.None) { Control = RazerControlCollection.Consumer },
            new(0x00AA, "Razer Basilisk V3 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00AB, "Razer Basilisk V3 Pro", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00CC, "Razer Basilisk V3 Pro 35K", WiredConnection, Id1F, 35_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00CD, "Razer Basilisk V3 Pro 35K", Receiver, Id1F, 35_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00B9, "Razer Basilisk V3 X HyperSpeed", Receiver, Id1F, 18_000, Rates1K, NewReceiverWait, RazerBattery.Level),

            new(0x00A3, "Razer Cobra", WiredConnection, IdFF, 8_500, Rates1K, ShortWait, RazerBattery.None),
            new(0x0094, "Razer Orochi V2", Receiver, Id1F, 18_000, Rates1K, AtherisWait, RazerBattery.Level),
            new(0x00E0, "Razer Orochi V2 (2026)", Receiver, Id1F, 18_000, Rates1K, AtherisWait, RazerBattery.Level),
            new(0x00B4, "Razer Naga V2 HyperSpeed", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.Level),
        ];
    }
}
