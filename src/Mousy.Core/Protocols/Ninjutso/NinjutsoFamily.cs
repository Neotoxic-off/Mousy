namespace Mousy.Core.Protocols.Ninjutso;

/// <summary>Ninjutso Sora V2 mice and receivers (vendor 0x1915, NinjaForce feature reports 5 and 4).</summary>
public sealed class NinjutsoFamily : IMouseFamily
{
    private const ushort NinjutsoVendorId = 0x1915;

    // hid.ts LEGACY_RECEIVERS and LEGACY_HIGH_RATE_RECEIVERS (NinjaForce CF1K2IOL.js lists the same three receivers).
    private static readonly HashSet<ushort> Receivers = [0xAE1C, 0xAE8C, 0xAE8A];
    private static readonly HashSet<ushort> FastReceivers = [0xAE8C, 0xAE8A];

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != NinjutsoVendorId || device.Interfaces.FirstOrDefault(NinjutsoDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new NinjutsoDriver(
            opener.OpenFeature(config), Receivers.Contains(device.ProductId), FastReceivers.Contains(device.ProductId), config.FeatureReportLength, delay);
    }
}
