namespace Mousy.Core.Protocols.Razer;

/// <summary>
/// Razer mice and HyperSpeed receivers of the catalog. The user's exception to "vendor-defined collections only"
/// (.chef.md): Razer vendor id with a catalog product id, that model's control collection only, opened with zero access
/// rights, read-only feature reports, each exchange holding the lock Synapse and OpenRGB share.
/// </summary>
public sealed class RazerFamily : IMouseFamily
{
    /// <summary>The named mutex Synapse and OpenRGB hold around each exchange (OpenRGB RazerDeviceGuard.cpp:50-61).</summary>
    internal const string SharedLockName = @"Global\RazerLinkReadWriteGuardMutex";

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != DeviceCatalog.RazerVendorId
            || DeviceCatalog.RazerModelOf(device.ProductId) is not { } model
            || ControlCollectionOf(device, model) is not { } control)
        {
            return null;
        }

        return new RazerDriver(opener.OpenFeatureWithoutAccess(control, SharedLockName), model, delay);
    }

    /// <summary>The model's control collection, with room for the whole report; null when the device does not expose it.</summary>
    internal static HidInterfaceInfo? ControlCollectionOf(DetectedDevice device, RazerModel model) =>
        device.Interfaces.FirstOrDefault(collection =>
            collection.VendorId == DeviceCatalog.RazerVendorId
            && collection.ProductId == model.ProductId
            && model.Control.Matches(collection)
            && collection.FeatureReportLength >= RazerProtocol.ReportLength);
}
