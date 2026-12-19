using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

internal sealed partial class DevicePage : UserControl
{
    private DevicePageViewModel? _viewModel;

    public DevicePage()
    {
        InitializeComponent();
    }

    // The navigation content control can reuse this view for another device: refresh the compiled bindings.
    public DevicePageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            Bindings.Update();
        }
    }
}
