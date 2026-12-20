using Mousy.Core.Protocols.HyperX;

namespace Mousy.Core;

/// <summary>
/// HyperX mice on NGENUITY 3.x numbered reports (HyperXFamily). Ids: OpenMouse mouse-protocol src/hyperx/universal.ts
/// lines 27-36 and 75-156 (commit 69cc6b9), each verified on hardware there. Left out: the first Pulsefire Haste
/// (NGenuity2 framing, no polling read) and every model with no published id; see docs/protocols/hyperx.md.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort HpVendorId = 0x03F0;

    private static IEnumerable<KnownDevice> HyperXMice =>
        HyperXTable.Models.Select(model => new KnownDevice(HpVendorId, model.ProductId, model.Name, DeviceKind.Mouse, model.Connection,
        [
            new(DeviceFeature.DpiStages, FeatureState.NotValidated),
            new(DeviceFeature.PollingRate, FeatureState.NotValidated),
        ]));

    /// <summary>Null for a product id outside the table: its collection is unknown, so it is never sent anything.</summary>
    internal static HyperXModel? HyperXModelOf(ushort productId) => HyperXTable.Models.FirstOrDefault(model => model.ProductId == productId);

    // A nested class is initialized on first use, so the table is ready whatever order the partial files initialize in.
    private static class HyperXTable
    {
        private const string Receiver = "Receiver";
        private const ushort Haste2SUsagePage = 0xFF90;
        private const ushort Haste2SUsage = 0xFF00;
        private const ushort Haste2WirelessUsagePage = 0xFF00;
        private const ushort Haste2WirelessUsage = 0x0001;

        public static IReadOnlyList<HyperXModel> Models { get; } =
        [
            new(0x0AB8, "HyperX Pulsefire Haste 2 S", WiredConnection, Haste2SUsagePage, Haste2SUsage),
            new(0x0BB8, "HyperX Pulsefire Haste 2 S", Receiver, Haste2SUsagePage, Haste2SUsage),
            new(0x0D97, "HyperX Pulsefire Haste 2 Wireless", WiredConnection, Haste2WirelessUsagePage, Haste2WirelessUsage),
            new(0x0F98, "HyperX Pulsefire Haste 2 Wireless", Receiver, Haste2WirelessUsagePage, Haste2WirelessUsage),
        ];
    }
}
