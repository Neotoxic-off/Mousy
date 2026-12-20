using Mousy.Core.Protocols.SteelSeries;

namespace Mousy.Core;

/// <summary>
/// SteelSeries mice that answer a battery or firmware read (SteelSeriesFamily; docs/protocols/steelseries.md). Ids and
/// reads: rivalcfg rivalcfg/devices/*.py (commit 189ff05). Left out: models with no read at all (Aerox 3, Aerox 5, Prime,
/// Prime+, Prime Mini, Rival 3 Gen 2, Rival 5) and models on interface 0 (Rival 100-700, Sensei); see the doc, section 5.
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
        SteppedBattery(0x187A, "SteelSeries Aerox 3 Wireless CS2 Dragon Lore Edition", WiredConnection),
        SteppedBattery(0x1878, "SteelSeries Aerox 3 Wireless CS2 Dragon Lore Edition", SteelSeriesReceiver),
        SteppedBattery(0x1854, "SteelSeries Aerox 5 Wireless", WiredConnection),
        SteppedBattery(0x1852, "SteelSeries Aerox 5 Wireless", SteelSeriesReceiver),
        SteppedBattery(0x185E, "SteelSeries Aerox 5 Wireless Destiny 2 Edition", WiredConnection),
        SteppedBattery(0x185C, "SteelSeries Aerox 5 Wireless Destiny 2 Edition", SteelSeriesReceiver),
        SteppedBattery(0x1862, "SteelSeries Aerox 5 Wireless Diablo IV Edition", WiredConnection),
        SteppedBattery(0x1860, "SteelSeries Aerox 5 Wireless Diablo IV Edition", SteelSeriesReceiver),
        SteppedBattery(0x185A, "SteelSeries Aerox 9 Wireless", WiredConnection),
        SteppedBattery(0x1858, "SteelSeries Aerox 9 Wireless", SteelSeriesReceiver),
        SteppedBattery(0x1876, "SteelSeries Aerox 9 Wireless WOW Edition", WiredConnection),
        SteppedBattery(0x1874, "SteelSeries Aerox 9 Wireless WOW Edition", SteelSeriesReceiver),
        SteppedBattery(0x1842, "SteelSeries Prime Wireless", WiredConnection),
        SteppedBattery(0x1840, "SteelSeries Prime Wireless", SteelSeriesReceiver),
        SteppedBattery(0x184A, "SteelSeries Prime Mini Wireless", WiredConnection),
        SteppedBattery(0x1848, "SteelSeries Prime Mini Wireless", SteelSeriesReceiver),

        // rival3.py lines 148-152: firmware `10 00`; 0x184C is the id of the firmware 0.37 Rival 3.
        SteelSeries(0x1824, "SteelSeries Rival 3", WiredConnection, new(null, SteelSeriesProtocol.Firmware(0x10))),
        SteelSeries(0x184C, "SteelSeries Rival 3", WiredConnection, new(null, SteelSeriesProtocol.Firmware(0x10))),

        // rival3_wireless.py lines 71-86 (battery `AA 01`, firmware `90 00`); rival3_wireless_gen2.py lines 72-78 (battery only).
        SteelSeries(0x1830, "SteelSeries Rival 3 Wireless", SteelSeriesReceiver, new(SteelSeriesProtocol.PercentBattery, SteelSeriesProtocol.Firmware(0x90))),
        SteelSeries(0x1872, "SteelSeries Rival 3 Wireless Gen 2", SteelSeriesReceiver, new(SteelSeriesProtocol.PercentBattery, null)),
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
