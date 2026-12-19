using CommunityToolkit.Mvvm.Messaging;
using H.NotifyIcon;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop;

/// <summary>Owns the windows and the tray icon; reacts to the shell messages.</summary>
public sealed partial class App : Application
{
    private readonly ShellViewModel _shell;
    private readonly bool _startHidden;
    private MainWindow? _mainWindow;
    private TrayFlyoutWindow? _flyout;
    private TaskbarIcon? _trayIcon;

    internal App(ShellViewModel shell, IMessenger messenger, bool startHidden)
    {
        _shell = shell;
        _startHidden = startHidden;
        InitializeComponent();

        // The tray icon keeps the app alive with no window open.
        DispatcherShutdownMode = DispatcherShutdownMode.OnExplicitShutdown;

        messenger.Register<App, ShowMainWindowMessage>(this, static (app, _) => app.ShowMainWindow());
        messenger.Register<App, ShowTrayFlyoutMessage>(this, static (app, _) => app.ShowTrayFlyout());
        messenger.Register<App, QuitMessage>(this, static (app, _) => app.Quit());
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _shell.Devices.RefreshCommand.Execute(null);
        _trayIcon = CreateTrayIcon();
        if (!_startHidden)
        {
            ShowMainWindow();
        }
    }

    private TaskbarIcon CreateTrayIcon()
    {
        MenuFlyout menu = new();
        menu.Items.Add(new MenuFlyoutItem { Text = "Open Mousy", Command = _shell.ShowMainWindowCommand });
        menu.Items.Add(new MenuFlyoutItem { Text = "Quit", Command = _shell.QuitCommand });

        TaskbarIcon icon = new()
        {
            ToolTipText = "Mousy: mice and keyboards",
            IconSource = new BitmapImage(new Uri("ms-appx:///Assets/AppIcon.ico")),
            NoLeftClickDelay = true,
            LeftClickCommand = _shell.ShowTrayFlyoutCommand,
            ContextFlyout = menu,
        };
        icon.ForceCreate(enablesEfficiencyMode: false);
        return icon;
    }

    private void ShowMainWindow()
    {
        _flyout?.AppWindow.Hide();
        _mainWindow ??= new MainWindow(_shell);
        _mainWindow.AppWindow.Show();
        _mainWindow.Activate();
    }

    private void ShowTrayFlyout()
    {
        _flyout ??= new TrayFlyoutWindow(_shell);
        _flyout.ShowNearCursor();
    }

    private void Quit()
    {
        _trayIcon?.Dispose();
        Exit();
    }
}
