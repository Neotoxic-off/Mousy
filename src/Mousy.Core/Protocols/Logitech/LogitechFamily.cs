namespace Mousy.Core.Protocols.Logitech;

/// <summary>
/// Logitech G mice and Lightspeed receivers on HID++ 2.0. Their HID++ interface has two vendor-defined collections on
/// page 0xFF00: usage 1 for short reports, usage 2 for long ones (spec 3.1); nothing else is ever opened.
/// </summary>
public sealed class LogitechFamily : IMouseFamily
{
    private const ushort LogitechVendorId = 0x046D;
    private const ushort HidppUsagePage = 0xFF00;
    private const ushort ShortReportUsage = 0x0001;
    private const ushort LongReportUsage = 0x0002;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != LogitechVendorId
            || device.Interfaces.FirstOrDefault(collection => IsHidpp(collection, LongReportUsage, LogitechProtocol.LongReportLength)) is not { } longReports)
        {
            return null;
        }

        HidInterfaceInfo? shortReports = device.Interfaces.FirstOrDefault(collection =>
            collection.InterfaceNumber == longReports.InterfaceNumber && IsHidpp(collection, ShortReportUsage, LogitechProtocol.ShortReportLength));
        IReadOnlyList<HidInterfaceInfo> collections = shortReports is null ? [longReports] : [shortReports, longReports];
        bool isReceiver = DeviceCatalog.Find(device.VendorId, device.ProductId)?.Connection is { } connection && connection != DeviceCatalog.WiredConnection;
        return new LogitechDriver(opener.OpenReports(collections), longReportsOnly: shortReports is null, isReceiver);
    }

    private static bool IsHidpp(HidInterfaceInfo collection, ushort usage, int reportLength) =>
        collection.UsagePage == HidppUsagePage && collection.Usage == usage && collection.OutputReportLength == reportLength;
}
