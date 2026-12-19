using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Mousy.Core;

namespace Mousy.Desktop.Views;

/// <summary>Functions for compiled x:Bind that turn view model state into theme brushes.</summary>
internal static class Look
{
    public static Brush StateBrush(FeatureState state) => Resource(state switch
    {
        FeatureState.Editable => "GoodBrush",
        FeatureState.NotValidated => "WarningBrush",
        FeatureState.Blocked => "DangerBrush",
        _ => "NeutralBrush",
    });

    public static Brush SupportBrush(bool isSupported) => Resource(isSupported ? "GoodBrush" : "WarningBrush");

    // A typed value the device would refuse is rejected, never adjusted: its box turns red until it is fixed.
    public static Brush ValidityStroke(bool isValid) => Resource(isValid ? "SurfaceStrokeBrush" : "DangerBrush");

    /// <summary>The chosen segment or chip is filled white, its text dark.</summary>
    public static Brush ChoiceFill(bool isSelected) => Resource(isSelected ? "SelectedStrokeBrush" : "SurfaceRaisedBrush");

    public static Brush ChoiceInk(bool isSelected) => Resource(isSelected ? "TextOnSelectedBrush" : "TextPrimaryBrush");

    private static Brush Resource(string key) => (Brush)Application.Current.Resources[key];
}
