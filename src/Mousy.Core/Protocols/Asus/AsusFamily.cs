namespace Mousy.Core.Protocols.Asus;

/// <summary>ASUS ROG and TUF mice that speak the 64-byte report-0 protocol on usage page FF01.</summary>
public sealed class AsusFamily : IMouseFamily
{
    private const ushort AsusVendorId = 0x0B05;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != AsusVendorId
            || DeviceCatalog.AsusModelOf(device.ProductId) is not { } model
            || device.Interfaces.FirstOrDefault(AsusDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new AsusDriver(opener.OpenReports([config]), model);
    }
}
