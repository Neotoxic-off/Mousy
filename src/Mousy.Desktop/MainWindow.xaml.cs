using Microsoft.UI.Xaml;
using Mousy.Desktop.ViewModels;
using Windows.Graphics;

namespace Mousy.Desktop;

internal sealed partial class MainWindow : Window
{
    private const int InitialWidth = 1100;
    private const int InitialHeight = 760;

    public MainWindow(ShellViewModel viewModel)
    {
        ViewModel = viewModel;
        InitializeComponent();
        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);
        AppWindow.Resize(new SizeInt32(InitialWidth, InitialHeight));

        // The app lives in the tray: closing the window only hides it.
        AppWindow.Closing += (sender, args) =>
        {
            args.Cancel = true;
            sender.Hide();
        };
    }

    public ShellViewModel ViewModel { get; }
}
