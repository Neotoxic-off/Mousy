using Windows.Devices.Enumeration;

namespace Mousy.Desktop.Devices;

/// <summary>Refreshes the devices when a HID interface comes or goes, and every 2 minutes for the battery.</summary>
internal sealed class DeviceMonitor : IDisposable
{
    // GUID_DEVINTERFACE_HID, present interfaces only.
    private const string HidInterfacesQuery =
        "System.Devices.InterfaceClassGuid:=\"{4D1E55B2-F16F-11CF-88CB-001111000030}\" AND System.Devices.InterfaceEnabled:=System.StructuredQueryType.Boolean#True";

    // A plug or unplug fires one event per HID collection: read once they stop.
    private static readonly TimeSpan SettleDelay = TimeSpan.FromMilliseconds(500);
    private static readonly TimeSpan BatteryPollInterval = TimeSpan.FromMinutes(2);

    private readonly DeviceService _devices;
    private readonly ITimer _settle;
    private readonly ITimer _batteryPoll;
    private readonly DeviceWatcher _watcher;

    // The first pass reports every HID interface already present; the app reads them at start anyway.
    private volatile bool _initialPassDone;

    public DeviceMonitor(DeviceService devices, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(time);
        _devices = devices;
        _settle = time.CreateTimer(_ => Refresh(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _batteryPoll = time.CreateTimer(_ => Refresh(), null, BatteryPollInterval, BatteryPollInterval);

        // Added, Updated and Removed must all have a handler, or the watcher stops reporting after its first pass.
        _watcher = DeviceInformation.CreateWatcher(HidInterfacesQuery, [], DeviceInformationKind.DeviceInterface);
        _watcher.Added += (_, _) => OnHidChanged();
        _watcher.Updated += (_, _) => OnHidChanged();
        _watcher.Removed += (_, _) => OnHidChanged();
        _watcher.EnumerationCompleted += (_, _) => _initialPassDone = true;
        _watcher.Start();
    }

    public void Dispose()
    {
        // Stop throws unless the watcher is running.
        if (_watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
        {
            _watcher.Stop();
        }

        _settle.Dispose();
        _batteryPoll.Dispose();
    }

    private void OnHidChanged()
    {
        if (_initialPassDone)
        {
            _ = _settle.Change(SettleDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void Refresh() => _ = _devices.RefreshAsync(CancellationToken.None);
}
