namespace Mousy.Core.Protocols.SteelSeries;

/// <summary>The SteelSeries mice of the catalog (vendor 0x1038, output reports on the vendor-defined collection of interface 3).</summary>
public sealed class SteelSeriesFamily : IMouseFamily
{
    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (DeviceCatalog.SteelSeriesModelOf(device.VendorId, device.ProductId) is not { } model
            || device.Interfaces.FirstOrDefault(SteelSeriesDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        bool isReceiver = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        return new SteelSeriesDriver(opener.OpenReports([config]), model, config.OutputReportLength, isReceiver);
    }
}
