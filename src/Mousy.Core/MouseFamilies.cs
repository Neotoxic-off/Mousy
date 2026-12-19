namespace Mousy.Core;

/// <summary>
/// Opens a HID collection the way a protocol needs it. One method per transport kind, so a family asks only for what it
/// speaks and the app keeps the one place that touches hid.dll.
/// </summary>
public interface IHidOpener
{
    /// <summary>Feature reports on a vendor-defined collection, opened for reading and writing.</summary>
    IHidTransport OpenFeature(HidInterfaceInfo collection);

    /// <summary>Input and output reports on the vendor-defined collections of one device interface.</summary>
    IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections);

    /// <summary>
    /// Feature reports on a collection opened with zero access rights, so its input reports can never be read; each
    /// exchange holds the named mutex lockName, shared with the vendor's software.
    /// </summary>
    IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName);
}

/// <summary>One protocol family: recognizes its mice and builds their driver. A new family is a new type in MouseDrivers.Families.</summary>
public interface IMouseFamily
{
    /// <summary>Null when the device is not one of this family's mice or its configuration collection is missing.</summary>
    IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay);
}
