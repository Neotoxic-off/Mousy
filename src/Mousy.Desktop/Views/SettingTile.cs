using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Mousy.Desktop.Views;

/// <summary>
/// One bento tile of a setting: title and an optional description at the top, the control (the content) at the
/// bottom. Its look is the implicit style in Themes/Mousy.xaml.
/// </summary>
internal sealed partial class SettingTile : ContentControl
{
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(SettingTile), new PropertyMetadata(string.Empty));

    public static readonly DependencyProperty DescriptionProperty = DependencyProperty.Register(
        nameof(Description), typeof(string), typeof(SettingTile), new PropertyMetadata(string.Empty, OnDescriptionChanged));

    private TextBlock? _description;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    protected override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        _description = GetTemplateChild("DescriptionText") as TextBlock;
        ShowDescription();
    }

    private static void OnDescriptionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((SettingTile)sender).ShowDescription();

    // An empty text block still takes a line: a tile without description is collapsed to its title.
    private void ShowDescription()
    {
        if (_description is not null)
        {
            _description.Visibility = string.IsNullOrEmpty(Description) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
