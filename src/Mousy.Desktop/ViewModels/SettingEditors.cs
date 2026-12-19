using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mousy.Core;

namespace Mousy.Desktop.ViewModels;

/// <summary>An on/off setting: a switch, sent when flipped.</summary>
internal sealed partial class ToggleSettingViewModel : SettingEditorViewModel
{
    public ToggleSettingViewModel(DeviceFeature feature, int value, Func<int, Task> send)
        : base(feature, value, send)
    {
        IsOn = value != 0;
    }

    public override TileKind Kind => TileKind.Toggle;

    [ObservableProperty]
    public partial bool IsOn { get; set; }

    partial void OnIsOnChanged(bool value) => SendCommand.Execute(value);

    [RelayCommand]
    private Task SendAsync(bool isOn) => SendIfChangedAsync(isOn ? 1 : 0);
}

/// <summary>A setting with a few choices side by side; a click sends one.</summary>
internal sealed class SegmentedSettingViewModel : SettingEditorViewModel
{
    public SegmentedSettingViewModel(SettingStatus setting, Func<int, string> labelOf, Func<int, Task> send)
        : base(setting.Feature, setting.Value, send)
    {
        Choices = [.. setting.Choices.Select(value =>
            new ChoiceViewModel(labelOf(value), $"{Name}: {labelOf(value)}", value, SelectAsync) { IsSelected = value == setting.Value })];
        Kind = TileSpans.ChoicesKindFor(Choices.Count);
    }

    public override TileKind Kind { get; }

    public IReadOnlyList<ChoiceViewModel> Choices { get; }

    private Task SelectAsync(ChoiceViewModel choice)
    {
        foreach (ChoiceViewModel other in Choices)
        {
            other.IsSelected = other == choice;
        }

        return SendIfChangedAsync(choice.Value);
    }
}

/// <summary>
/// A setting on a scale: the slider moves over the indexes of its choices, so it stops only on allowed values.
/// Its value is sent on Commit (pointer released, key released), not on every step of a drag.
/// </summary>
internal sealed partial class SliderSettingViewModel : SettingEditorViewModel
{
    private readonly IReadOnlyList<int> _choices;
    private readonly Func<int, string> _labelOf;

    public SliderSettingViewModel(SettingStatus setting, Func<int, string> labelOf, Func<int, Task> send)
        : base(setting.Feature, setting.Value, send)
    {
        _choices = setting.Choices;
        _labelOf = labelOf;
        LastIndex = _choices.Count - 1;
        Index = SettingControls.IndexNearest(_choices, setting.Value);
    }

    public override TileKind Kind => TileKind.Slider;

    /// <summary>The slider's maximum; its minimum is 0.</summary>
    public double LastIndex { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ValueText))]
    public partial double Index { get; set; }

    public string ValueText => _labelOf(Selected);

    // The slider snaps to whole steps between 0 and LastIndex; rounding only guards against a fractional value.
    private int Selected => _choices[Math.Clamp((int)Math.Round(Index), 0, _choices.Count - 1)];

    [RelayCommand]
    private Task CommitAsync() => SendIfChangedAsync(Selected);
}
