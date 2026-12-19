using CommunityToolkit.Mvvm.Messaging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using Mousy.Desktop.Devices;
using Mousy.Desktop.Hid;
using Mousy.Desktop.ViewModels;
using Mousy.Desktop.Widgets;

namespace Mousy.Desktop;

/// <summary>Composition root: builds the services and view models, then starts XAML.</summary>
internal static class Program
{
    private const string InstanceKey = "mousy-main";
    private const string ComServerArgument = "-RegisterProcessAsComServer";

    // Not async: on an async Main, [STAThread] lands on the hidden compiler entry point's callee, so XAML ran in an MTA
    // and UI Automation (Narrator) calls crashed in Microsoft.UI.Xaml.dll.
    [STAThread]
    private static int Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        // One process owns every HID handle, so the app and the widget never write to a device at the same time.
        AppInstance mainInstance = AppInstance.FindOrRegisterForKey(InstanceKey);
        if (!mainInstance.IsCurrent)
        {
            // The redirect must not block the STA thread's message pump: run it on a worker, as the Windows App SDK docs do.
            AppActivationArguments activation = AppInstance.GetCurrent().GetActivatedEventArgs();
            Task.Run(() => mainInstance.RedirectActivationToAsync(activation).AsTask()).Wait();
            return 0;
        }

        IMessenger messenger = WeakReferenceMessenger.Default;
        using DeviceService devices = new(HidEnumerator.Enumerate, new HidOpener(), messenger);
        using DeviceMonitor monitor = new(devices, TimeProvider.System);
        using ComServer widgetServer = ComServer.Register(new DevicesWidgetProvider(devices, messenger));
        bool startedByWidgetHost = args.Contains(ComServerArgument, StringComparer.OrdinalIgnoreCase);

        // Built on the UI thread, which orders its decisions; kept here so it lives, and is disposed, with the app.
        LowBatteryNotifier? batteryAlerts = null;
        Application.Start(startParameters =>
        {
            DispatcherQueue uiQueue = DispatcherQueue.GetForCurrentThread();
            DispatcherQueueSynchronizationContext uiContext = new(uiQueue);
            SynchronizationContext.SetSynchronizationContext(uiContext);

            batteryAlerts = new LowBatteryNotifier(devices, messenger, uiContext);
            ShellViewModel shell = new(new DevicesViewModel(devices, messenger, uiContext), devices, messenger, uiContext);
            _ = new App(shell, messenger, startHidden: startedByWidgetHost);

            // A second launch is redirected here on a worker thread: hop to the UI thread before showing the window.
            mainInstance.Activated += (_, _) => uiQueue.TryEnqueue(() => messenger.Send(new ShowMainWindowMessage()));
        });
        batteryAlerts?.Dispose();
        return 0;
    }
}
