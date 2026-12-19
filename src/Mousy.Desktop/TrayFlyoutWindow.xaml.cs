using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Mousy.Desktop.ViewModels;
using Windows.Graphics;
using Windows.System;
using Windows.Win32;

namespace Mousy.Desktop;

/// <summary>A borderless window shown above the taskbar, like the volume or battery flyout.</summary>
internal sealed partial class TrayFlyoutWindow : Window
{
    private const int FlyoutWidth = 360;
    private const int FlyoutHeight = 420;
    private const int ScreenMargin = 12;

    public TrayFlyoutWindow(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();

        AppWindow.IsShownInSwitchers = false;
        if (AppWindow.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsResizable = false;
            presenter.IsMaximizable = false;
            presenter.IsMinimizable = false;
            presenter.SetBorderAndTitleBar(hasBorder: true, hasTitleBar: false);
        }

        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated)
            {
                AppWindow.Hide();
            }
        };
    }

    public ShellViewModel ViewModel { get; }

    public void ShowNearCursor()
    {
        PInvoke.GetCursorPos(out System.Drawing.Point cursor);
        RectInt32 workArea = DisplayArea.GetFromPoint(new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Primary).WorkArea;
        double scale = Content.XamlRoot?.RasterizationScale ?? 1.0;
        int width = (int)(FlyoutWidth * scale);
        int height = (int)(FlyoutHeight * scale);
        int margin = (int)(ScreenMargin * scale);

        AppWindow.MoveAndResize(new RectInt32(
            workArea.X + workArea.Width - width - margin,
            workArea.Y + workArea.Height - height - margin,
            width,
            height));
        Activate();
    }

    private void OnKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == VirtualKey.Escape)
        {
            AppWindow.Hide();
        }
    }
}
