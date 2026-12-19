using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

internal sealed partial class HomePage : UserControl
{
    private HomePageViewModel? _viewModel;

    public HomePage()
    {
        InitializeComponent();
    }

    // The navigation content control can reuse this view for another page: refresh the compiled bindings.
    public HomePageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            Bindings.Update();
        }
    }
}
