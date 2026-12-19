using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

/// <summary>Picks the view for the page view model selected in the navigation pane.</summary>
internal sealed partial class PageTemplateSelector : DataTemplateSelector
{
    public DataTemplate? Home { get; set; }

    public DataTemplate? Device { get; set; }

    public DataTemplate? Receiver { get; set; }

    public DataTemplate? Supported { get; set; }

    // UI Automation (Narrator) asks for a template with a null item: no page, no template.
    protected override DataTemplate? SelectTemplateCore(object? item) => item switch
    {
        null => null,
        HomePageViewModel => Home ?? throw new InvalidOperationException("The Home page template is not set."),
        DevicePageViewModel => Device ?? throw new InvalidOperationException("The Device page template is not set."),
        ReceiverPageViewModel => Receiver ?? throw new InvalidOperationException("The Receiver page template is not set."),
        SupportedDevicesPageViewModel => Supported ?? throw new InvalidOperationException("The Supported page template is not set."),
        _ => throw new ArgumentOutOfRangeException(nameof(item), item.GetType().Name, "No view for this page."),
    };

    protected override DataTemplate? SelectTemplateCore(object? item, DependencyObject container) => SelectTemplateCore(item);
}
