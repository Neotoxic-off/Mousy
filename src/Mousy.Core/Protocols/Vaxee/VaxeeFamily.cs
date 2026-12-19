namespace Mousy.Core.Protocols.Vaxee;

/// <summary>VAXEE mice and receivers (Control Center feature report 0x0E).</summary>
public sealed class VaxeeFamily : IMouseFamily
{
    private const ushort VaxeeVendorId = 0x3057;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != VaxeeVendorId || device.Interfaces.FirstOrDefault(VaxeeDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        bool isReceiver = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        return new VaxeeDriver(opener.OpenFeature(config), device.ProductId, isReceiver, delay);
    }
}
