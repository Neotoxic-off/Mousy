using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

internal sealed partial class DeviceList : UserControl
{
    public DeviceList()
    {
        InitializeComponent();
    }

    public DevicesViewModel? ViewModel { get; set; }
}
