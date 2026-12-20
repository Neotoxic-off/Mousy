using Mousy.Core.Protocols.SteelSeries;

namespace Mousy.Core;

/// <summary>
/// SteelSeries mice that answer a battery or firmware read (SteelSeriesFamily; docs/protocols/steelseries.md). Ids and
/// reads: rivalcfg rivalcfg/devices/*.py (commit 189ff05). Only the Aerox 3 Wireless is proven on hardware to expose the
/// interface 3 vendor page (OpenMouse mouse-protocol src/steelseries/devices.ts lines 389-415, commit 69cc6b9); the other
/// models with a read wait in the doc. Left out: models with no read at all (Aerox 3, Aerox 5, Prime, Prime+, Prime Mini,
/// Rival 3 Gen 2, Rival 5) and models on interface 0 (Rival 100-700, Sensei); see the doc, section 5.
/// </summary>
public static partial class DeviceCatalog
{
    private const ushort SteelSeriesVendorId = 0x1038;
    private const string SteelSeriesReceiver = "2.4 GHz receiver";

    // Members below are expression-bodied, not fields: All reads them, and the field initializers of the files of a
    // partial class run in no set order.
    private static (KnownDevice Device, SteelSeriesModel Model)[] SteelSeriesModels =>
    [
        SteppedBattery(0x183A, "SteelSeries Aerox 3 Wireless", WiredConnection),
        SteppedBattery(0x1838, "SteelSeries Aerox 3 Wireless", SteelSeriesReceiver),
    ];

    private static IEnumerable<KnownDevice> SteelSeriesMice => SteelSeriesModels.Select(model => model.Device);

    // DPI and polling are write-only (rivalcfg defines no getter); no write is validated.
    private static IReadOnlyList<FeatureSupport> SteelSeriesFeatures =>
    [
        new(DeviceFeature.DpiStages, FeatureState.NotValidated),
        new(DeviceFeature.PollingRate, FeatureState.NotValidated),
    ];

    /// <summary>The reads of a SteelSeries model; null for any other device.</summary>
    internal static SteelSeriesModel? SteelSeriesModelOf(ushort vendorId, ushort productId) =>
        SteelSeriesModels.Where(model => model.Device.VendorId == vendorId && model.Device.ProductId == productId)
            .Select(model => model.Model)
            .FirstOrDefault();

    // The Aerox and Prime Wireless battery read, `92` on the cable and `D2` through the receiver.
    private static (KnownDevice Device, SteelSeriesModel Model) SteppedBattery(ushort productId, string name, string connection) =>
        SteelSeries(productId, name, connection, new(SteelSeriesProtocol.SteppedBattery(viaReceiver: connection != WiredConnection), null));

    private static (KnownDevice Device, SteelSeriesModel Model) SteelSeries(ushort productId, string name, string connection, SteelSeriesModel model) =>
        (new(SteelSeriesVendorId, productId, name, DeviceKind.Mouse, connection, SteelSeriesFeatures), model);
}
