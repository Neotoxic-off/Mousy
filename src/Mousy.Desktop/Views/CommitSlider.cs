using System.Windows.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace Mousy.Desktop.Views;

/// <summary>
/// A slider bound through Position instead of Value, which runs CommitCommand when the user lets go of it: pointer
/// released (thumb or track) or a key released (arrows, Page Up/Down, Home, End). Position follows the drag live, so a
/// label can show the value, while the device gets one write per gesture.
/// </summary>
internal sealed partial class CommitSlider : Slider
{
    public static readonly DependencyProperty PositionProperty = DependencyProperty.Register(
        nameof(Position), typeof(double), typeof(CommitSlider), new PropertyMetadata(0.0, OnPositionChanged));

    public static readonly DependencyProperty CommitCommandProperty = DependencyProperty.Register(
        nameof(CommitCommand), typeof(ICommand), typeof(CommitSlider), new PropertyMetadata(null));

    public CommitSlider()
    {
        // The thumb and the slider mark these events handled while dragging: listen to handled ones too.
        AddHandler(PointerReleasedEvent, new PointerEventHandler((_, _) => Commit()), handledEventsToo: true);
        AddHandler(PointerCaptureLostEvent, new PointerEventHandler((_, _) => Commit()), handledEventsToo: true);
        AddHandler(KeyUpEvent, new KeyEventHandler((_, _) => Commit()), handledEventsToo: true);
    }

    public double Position
    {
        get => (double)GetValue(PositionProperty);
        set => SetValue(PositionProperty, value);
    }

    public ICommand? CommitCommand
    {
        get => (ICommand?)GetValue(CommitCommandProperty);
        set => SetValue(CommitCommandProperty, value);
    }

    // Only a slider the user holds (it has focus) moves Position: a Value cut to a range being set by a binding never leaves.
    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        if (FocusState != FocusState.Unfocused)
        {
            Position = newValue;
        }
    }

    // Bindings set the range in any order, and a recycled slider keeps its old range: show Position again once it fits.
    protected override void OnMinimumChanged(double oldMinimum, double newMinimum)
    {
        base.OnMinimumChanged(oldMinimum, newMinimum);
        Value = Position;
    }

    protected override void OnMaximumChanged(double oldMaximum, double newMaximum)
    {
        base.OnMaximumChanged(oldMaximum, newMaximum);
        Value = Position;
    }

    private static void OnPositionChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) =>
        ((CommitSlider)sender).Value = (double)args.NewValue;

    private void Commit()
    {
        Position = Value;
        CommitCommand?.Execute(null);
    }
}
