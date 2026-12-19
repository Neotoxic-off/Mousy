namespace Mousy.Core.Protocols.WlMouse;

/// <summary>WLMOUSE and Lamzu mice and receivers (CompX page/command protocol).</summary>
public sealed class WlMouseFamily : IMouseFamily
{
    // Vendors whose catalog devices all speak CompX with the mouse on target 0x02: WLMOUSE, Lamzu's CompX ODM id, Lamzu.
    private static readonly HashSet<ushort> CompxVendorIds = [0x36A7, 0x373E, 0x37B0];

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (!CompxVendorIds.Contains(device.VendorId) || device.Interfaces.FirstOrDefault(WlMouseDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        bool isWireless = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        HashSet<DeviceFeature> listed = [.. device.Features.Select(feature => feature.Feature)];
        return new WlMouseDriver(
            opener.OpenFeature(config),
            MouseDrivers.EditableFeatures(device),
            isWireless,
            delay,
            DeviceCatalog.CompxLimitsOf(device.VendorId, device.ProductId),
            listed);
    }
}
