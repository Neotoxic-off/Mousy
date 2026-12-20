namespace Mousy.Core.Protocols.HyperX;

/// <summary>HyperX mice that speak NGENUITY 3.x ("universal") numbered reports on a vendor-defined collection.</summary>
public sealed class HyperXFamily : IMouseFamily
{
    private const ushort HpVendorId = 0x03F0;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != HpVendorId
            || DeviceCatalog.HyperXModelOf(device.ProductId) is not { } model
            || device.Interfaces.FirstOrDefault(collection => HyperXDriver.IsConfigInterface(collection, model)) is not { } config)
        {
            return null;
        }

        return new HyperXDriver(opener.OpenReports([config]));
    }
}
