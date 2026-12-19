using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

internal sealed partial class ReceiverPage : UserControl
{
    private ReceiverPageViewModel? _viewModel;

    public ReceiverPage()
    {
        InitializeComponent();
    }

    // The navigation content control can reuse this view for another receiver: refresh the compiled bindings.
    public ReceiverPageViewModel? ViewModel
    {
        get => _viewModel;
        set
        {
            _viewModel = value;
            Bindings.Update();
        }
    }
}
