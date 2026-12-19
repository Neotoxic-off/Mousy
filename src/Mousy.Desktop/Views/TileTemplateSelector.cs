using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Views;

/// <summary>Picks a tile's view by its kind: Templates holds one template keyed by each TileKind name the page shows.</summary>
internal sealed partial class TileTemplateSelector : DataTemplateSelector
{
    public ResourceDictionary Templates { get; set; } = new();

    // UI Automation can ask for a template with a null item: no tile, no template.
    protected override DataTemplate? SelectTemplateCore(object? item)
    {
        if (item is null)
        {
            return null;
        }

        if (item is not ITile tile)
        {
            throw new ArgumentOutOfRangeException(nameof(item), item.GetType().Name, "Not a tile.");
        }

        string key = tile.Kind.ToString();
        return Templates.TryGetValue(key, out object? template) && template is DataTemplate found
            ? found
            : throw new InvalidOperationException($"TileTemplateSelector has no template keyed {key}.");
    }

    protected override DataTemplate? SelectTemplateCore(object? item, DependencyObject container) => SelectTemplateCore(item);
}
