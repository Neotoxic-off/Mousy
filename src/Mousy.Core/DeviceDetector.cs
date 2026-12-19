namespace Mousy.Core;

public static class DeviceDetector
{
    private const ushort GenericDesktopPage = 0x01;
    private const ushort MouseUsage = 0x02;
    private const ushort KeyboardUsage = 0x06;

    /// <summary>Groups HID collections into physical keyboards and mice; everything else is dropped.</summary>
    public static IReadOnlyList<DetectedDevice> Detect(IEnumerable<HidInterfaceInfo> interfaces)
    {
        ArgumentNullException.ThrowIfNull(interfaces);
        return [.. interfaces
            .GroupBy(item => (item.VendorId, item.ProductId))
            .Select(group => ToDevice([.. group.OrderBy(item => item.InterfaceNumber)]))
            .OfType<DetectedDevice>()
            .OrderBy(device => device.Kind)
            .ThenBy(device => device.Name, StringComparer.CurrentCulture)];
    }

    private static DetectedDevice? ToDevice(List<HidInterfaceInfo> interfaces)
    {
        HidInterfaceInfo first = interfaces[0];
        KnownDevice? known = DeviceCatalog.Find(first.VendorId, first.ProductId);
        DeviceKind? kind = known?.Kind ?? KindFromUsages(interfaces);
        if (kind is null)
        {
            return null;
        }

        return new DetectedDevice(
            first.VendorId,
            first.ProductId,
            known?.Name ?? NameFromInterfaces(interfaces),
            kind.Value,
            known?.Support ?? DeviceSupport.Unsupported,
            known?.Features ?? [],
            interfaces);
    }

    // A wireless mouse receiver also exposes a keyboard collection (and a keyboard a mouse one):
    // the lowest interface number carries the device's main role.
    private static DeviceKind? KindFromUsages(List<HidInterfaceInfo> interfaces)
    {
        foreach (HidInterfaceInfo item in interfaces.Where(item => item.UsagePage == GenericDesktopPage))
        {
            if (item.Usage == MouseUsage)
            {
                return DeviceKind.Mouse;
            }

            if (item.Usage == KeyboardUsage)
            {
                return DeviceKind.Keyboard;
            }
        }

        return null;
    }

    private static string NameFromInterfaces(List<HidInterfaceInfo> interfaces)
    {
        string? productName = interfaces.Select(item => item.ProductName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name));
        return productName?.Trim() ?? $"{interfaces[0].VendorId:X4}:{interfaces[0].ProductId:X4}";
    }
}
