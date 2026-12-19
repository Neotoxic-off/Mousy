namespace Mousy.Core.Protocols.Glorious;

/// <summary>Glorious mice on the SinoWealth protocol (feature reports 5 and 4 on usage page FF00).</summary>
public sealed class GloriousSinowealthFamily : IMouseFamily
{
    private const ushort GloriousVendorId = 0x3794;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);

        // shortcut: needs reports 5 and 4 on two collections, as OpenRGB finds them; a one-collection descriptor is not served.
        if (device.VendorId != GloriousVendorId
            || device.Interfaces.FirstOrDefault(GloriousSinowealthDriver.IsCommandInterface) is not { } commands
            || device.Interfaces.FirstOrDefault(GloriousSinowealthDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new GloriousSinowealthDriver(opener.OpenFeature(commands), opener.OpenFeature(config), delay);
    }
}
