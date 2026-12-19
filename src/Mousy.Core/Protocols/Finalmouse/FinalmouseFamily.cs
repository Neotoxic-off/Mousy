namespace Mousy.Core.Protocols.Finalmouse;

/// <summary>Finalmouse Ultralight X and Starlight X receivers and mice (xpanel's report framing on usage page FF00).</summary>
public sealed class FinalmouseFamily : IMouseFamily
{
    private const ushort FinalmouseVendorId = 0x361D;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != FinalmouseVendorId
            || !FinalmouseProtocol.Models.TryGetValue(device.ProductId, out FinalmouseModel? model)
            || device.Interfaces.FirstOrDefault(FinalmouseDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        bool isReceiver = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        return new FinalmouseDriver(opener.OpenReports([config]), model, isReceiver);
    }
}
