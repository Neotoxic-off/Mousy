using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Windows.AppNotifications;
using Microsoft.Windows.AppNotifications.Builder;
using Mousy.Core;
using Mousy.Core.Automation;

namespace Mousy.Desktop.Devices;

/// <summary>Shows a Windows notification when a mouse battery runs low; a click on it opens the app.</summary>
internal sealed class LowBatteryNotifier : IRecipient<DevicesChangedMessage>, IDisposable
{
    private readonly LowBatteryAlerts _alerts = new();
    private readonly DeviceService _devices;
    private readonly IMessenger _messenger;
    private readonly SynchronizationContext _uiContext;

    public LowBatteryNotifier(DeviceService devices, IMessenger messenger, SynchronizationContext uiContext)
    {
        _devices = devices;
        _messenger = messenger;
        _uiContext = uiContext;

        // The click handler goes first: Register can deliver a click right away.
        AppNotificationManager.Default.NotificationInvoked += OnInvoked;
        AppNotificationManager.Default.Register();
        messenger.Register(this);
    }

    // DeviceService sends this from a worker thread; the UI thread keeps the decisions in order.
    public void Receive(DevicesChangedMessage message) => _uiContext.Post(_ => Check(), null);

    public void Dispose()
    {
        _messenger.Unregister<DevicesChangedMessage>(this);
        AppNotificationManager.Default.NotificationInvoked -= OnInvoked;
        AppNotificationManager.Default.Unregister();
    }

    private void Check()
    {
        foreach (DeviceSnapshot snapshot in _devices.Snapshots)
        {
            if (snapshot is { Device.Kind: DeviceKind.Mouse, Mouse.Battery: { } battery }
                && _alerts.ShouldAlert(snapshot.Device.Id, battery.Percent, battery.IsCharging))
            {
                Show(snapshot.Device.Name, battery.Percent);
            }
        }
    }

    private static void Show(string deviceName, int? percent)
    {
        AppNotification notification = new AppNotificationBuilder()
            .AddText(string.Format(CultureInfo.InvariantCulture, "{0} battery at {1}%", deviceName, percent))
            .BuildNotification();
        AppNotificationManager.Default.Show(notification);
    }

    private void OnInvoked(AppNotificationManager sender, AppNotificationActivatedEventArgs args) =>
        _uiContext.Post(_ => _messenger.Send(new ShowMainWindowMessage()), null);
}
