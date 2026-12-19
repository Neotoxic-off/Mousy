namespace Mousy.Core;

public enum DeviceKind
{
    Mouse,
    Keyboard,
}

public enum DeviceSupport
{
    /// <summary>Protocol validated on real hardware: reads and writes allowed.</summary>
    Supported,

    /// <summary>Protocol known but not validated on real hardware: reads only.</summary>
    ReadOnly,

    /// <summary>Detected keyboard or mouse with no known protocol.</summary>
    Unsupported,
}

/// <summary>One HID top-level collection, as Windows enumerates it.</summary>
public sealed record HidInterfaceInfo(
    string Path,
    ushort VendorId,
    ushort ProductId,
    int InterfaceNumber,
    ushort UsagePage,
    ushort Usage,
    string ProductName,
    int FeatureReportLength = 0,
    ushort VersionNumber = 0,
    int InputReportLength = 0,
    int OutputReportLength = 0)
{
    private const ushort FirstVendorDefinedPage = 0xFF00;

    public bool IsVendorDefined => UsagePage >= FirstVendorDefinedPage;
}

/// <summary>One USB id of a model; a model has one id per link (Connection: wired, 8K receiver...). Features are in display order.</summary>
public sealed record KnownDevice(ushort VendorId, ushort ProductId, string Name, DeviceKind Kind, string Connection, IReadOnlyList<FeatureSupport> Features)
{
    public string Id => $"{VendorId:X4}:{ProductId:X4}";

    /// <summary>Supported once at least one feature is validated on real hardware.</summary>
    public DeviceSupport Support =>
        Features.Any(feature => feature.State == FeatureState.Editable) ? DeviceSupport.Supported : DeviceSupport.ReadOnly;
}

/// <summary>Features is empty for a device missing from the catalog.</summary>
public sealed record DetectedDevice(
    ushort VendorId,
    ushort ProductId,
    string Name,
    DeviceKind Kind,
    DeviceSupport Support,
    IReadOnlyList<FeatureSupport> Features,
    IReadOnlyList<HidInterfaceInfo> Interfaces)
{
    public string Id => $"{VendorId:X4}:{ProductId:X4}";

    /// <summary>Null when the catalog does not list the feature for this device.</summary>
    public FeatureState? StateOf(DeviceFeature feature) =>
        Features.Where(support => support.Feature == feature).Select(support => (FeatureState?)support.State).FirstOrDefault();

    /// <summary>USB bcdDevice as "major.minor"; most vendors store their firmware version there.</summary>
    public string UsbRevision
    {
        get
        {
            // bcdDevice is binary-coded decimal, so each hex digit is one decimal digit.
            ushort bcd = Interfaces.Count == 0 ? (ushort)0 : Interfaces[0].VersionNumber;
            return $"{bcd >> 8:X}.{bcd & 0xFF:X2}";
        }
    }
}
