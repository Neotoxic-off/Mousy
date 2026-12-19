namespace Mousy.Core.Protocols.Report8;

/// <summary>
/// The report-8 flash mice of the catalog (Pulsar, VXE, G-Wolves). Matched by catalog USB id, not by vendor: vendor 0x3554
/// is shared by CompX brands on other protocols.
/// </summary>
public sealed class Report8Family : IMouseFamily
{
    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (DeviceCatalog.Report8ModelOf(device.VendorId, device.ProductId) is not { } model
            || device.Interfaces.FirstOrDefault(Report8Driver.IsConfigCollection) is not { } config)
        {
            return null;
        }

        bool isReceiver = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        return new Report8Driver(opener.OpenReports([config]), model, isReceiver);
    }
}
