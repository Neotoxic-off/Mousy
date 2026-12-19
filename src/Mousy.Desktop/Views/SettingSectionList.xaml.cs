using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

/// <summary>The sections of a device or receiver page: a title, then a bento of one tile per setting.</summary>
internal sealed partial class SettingSectionList : UserControl
{
    private IReadOnlyList<SettingSectionViewModel> _sections = [];

    public SettingSectionList()
    {
        InitializeComponent();
    }

    // Set once by the page's compiled binding, after InitializeComponent: refresh the inner bindings.
    public IReadOnlyList<SettingSectionViewModel> Sections
    {
        get => _sections;
        set
        {
            _sections = value;
            Bindings.Update();
        }
    }
}
