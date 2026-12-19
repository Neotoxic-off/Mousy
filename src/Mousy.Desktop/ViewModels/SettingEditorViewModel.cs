using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>One value of a segmented choice (a setting, a polling rate); a click sends it.</summary>
internal sealed partial class ChoiceViewModel(string label, string automationName, int value, Func<ChoiceViewModel, Task> select) : ObservableObject
{
    public string Label { get; } = label;

    public string AutomationName { get; } = automationName;

    public int Value { get; } = value;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    [RelayCommand]
    private Task SelectAsync() => select(this);
}

/// <summary>
/// Editor of one setting of the mouse or its receiver, as one tile of a section. The control (switch, segmented
/// choice, slider) is picked from the setting's choices by SettingControls; only those choices can be sent, so the
/// driver never gets a value it would reject. A value is sent once, when it differs from what the device holds.
/// </summary>
internal abstract class SettingEditorViewModel(DeviceFeature feature, int value, Func<int, Task> send) : ObservableObject, ISettingRow
{
    public DeviceFeature Feature { get; } = feature;

    public abstract TileKind Kind { get; }

    public string Name { get; } = DeviceText.NameOf(feature);

    public string Description { get; } = DeviceText.DescriptionOf(feature);

    /// <summary>What the device holds, or what was last sent to it.</summary>
    protected int Stored { get; private set; } = value;

    /// <summary>An editor per setting the device reported and the catalog marks Editable for it, in the device's order.</summary>
    public static IReadOnlyList<SettingEditorViewModel> For(IEnumerable<SettingStatus> settings, DeviceSnapshot snapshot, DeviceService devices) =>
        [.. settings
            .Where(setting => snapshot.Device.Features.Contains(new FeatureSupport(setting.Feature, FeatureState.Editable)))
            .Select(setting => Create(setting, value => devices.ChangeMouseAsync(
                snapshot,
                (driver, cancellationToken) => driver.SetSettingAsync(setting.Feature, value, cancellationToken),
                CancellationToken.None)))];

    /// <summary>The editor whose control fits the setting's choices.</summary>
    public static SettingEditorViewModel Create(SettingStatus setting, Func<int, Task> send)
    {
        ArgumentNullException.ThrowIfNull(setting);
        return SettingControls.For(setting.Feature, setting.Choices) switch
        {
            SettingControl.Toggle => new ToggleSettingViewModel(setting.Feature, setting.Value, send),
            SettingControl.Slider => new SliderSettingViewModel(setting, value => DeviceText.SettingValueOf(setting.Feature, value), send),
            _ => new SegmentedSettingViewModel(setting, value => DeviceText.SettingValueOf(setting.Feature, value), send),
        };
    }

    protected Task SendIfChangedAsync(int value)
    {
        if (value == Stored)
        {
            return Task.CompletedTask;
        }

        Stored = value;
        return send(value);
    }
}
