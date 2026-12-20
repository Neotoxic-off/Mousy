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
        private const byte IdFF = 0xFF;

        // openrazer's waits between request and reply (razermouse_driver.h:138-141).
        private static readonly TimeSpan ShortWait = TimeSpan.FromMicroseconds(600);
        private static readonly TimeSpan NewReceiverWait = TimeSpan.FromMilliseconds(31);
        private static readonly TimeSpan ViperReceiverWait = TimeSpan.FromMicroseconds(59_900);

        private static readonly int[] Rates1K = [125, 250, 500, 1000];
        private static readonly int[] Rates8K = [125, 250, 500, 1000, 2000, 4000, 8000];

        // Read-only: no Razer is validated on real hardware yet (.chef.md, Razer exception).
        public static readonly IReadOnlyList<FeatureSupport> Features =
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
        ];

        /// <summary>
        /// The Razer rows of docs/protocols/top-100-mice.md with a hardware proof (docs/protocols/razer.md section 7:
        /// OpenMouse `verified: true`, a capture or a hardware test record); ids, transaction id, polling, max DPI, battery,
        /// waits from openrazer and OpenMouse. The other top-100 Razer ids wait for proof (razer.md section 7.1).
        /// </summary>
        public static readonly IReadOnlyList<RazerModel> Models =
        [
            // Max DPI 30000 as OpenMouse, verified on this mouse (openrazer says 35000).
            new(0x00B6, "Razer DeathAdder V3 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00B7, "Razer DeathAdder V3 Pro", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),

            // DPI read through the no-store byte, as OpenMouse's hardware-tested Viper Mini driver (viper-mini-hid.test.ts:35-40).
            new(0x008A, "Razer Viper Mini", WiredConnection, IdFF, 8_500, Rates1K, ShortWait, RazerBattery.None) { DpiStore = 0x00 },
            new(0x00A5, "Razer Viper V2 Pro", WiredConnection, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),

            // openrazer reads legacy polling here, OpenMouse (verified) the extended one: the driver tries both.
            new(0x00A6, "Razer Viper V2 Pro", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },
            new(0x00B8, "Razer Viper V3 HyperSpeed", Receiver, Id1F, 30_000, Rates1K, ViperReceiverWait, RazerBattery.Level),
            new(0x00C0, "Razer Viper V3 Pro", WiredConnection, Id1F, 35_000, Rates1K, NewReceiverWait, RazerBattery.LevelAndCharging),
            new(0x00C1, "Razer Viper V3 Pro", Receiver, Id1F, 35_000, Rates8K, ViperReceiverWait, RazerBattery.LevelAndCharging) { PrefersExtendedPolling = true },

            new(0x00A3, "Razer Cobra", WiredConnection, IdFF, 8_500, Rates1K, ShortWait, RazerBattery.None),
            new(0x00B4, "Razer Naga V2 HyperSpeed", Receiver, Id1F, 30_000, Rates1K, NewReceiverWait, RazerBattery.Level),
        ];
    }
}
