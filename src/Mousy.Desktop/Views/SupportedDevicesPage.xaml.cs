using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

internal sealed partial class SupportedDevicesPage : UserControl
{
    private SupportedDevicesPageViewModel? _viewModel;

    public SupportedDevicesPage()
    {
        InitializeComponent();
    }

    public SupportedDevicesPageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            Bindings.Update();
        }
    }
}
