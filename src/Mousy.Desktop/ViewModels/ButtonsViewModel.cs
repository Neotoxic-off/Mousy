using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>One button: what it does now and the actions it can get; a pick in its menu is sent at once.</summary>
internal sealed partial class ButtonRowViewModel : ObservableObject
{
    private readonly DeviceSnapshot _snapshot;
    private readonly DeviceService _devices;
    private readonly IReadOnlyList<ButtonActionChoice> _choices;
    private ButtonAction _stored;

    public ButtonRowViewModel(ButtonBinding binding, bool isEditable, DeviceSnapshot snapshot, DeviceService devices)
    {
        _snapshot = snapshot;
        _devices = devices;
        _stored = binding.Action;
        _choices = ButtonActionChoices.For(binding.Action);
        Button = binding.Button;
        Name = DeviceText.ButtonNameOf(binding.Button);
        IsEditable = isEditable;
        ChoiceLabels = [.. _choices.Select(choice => choice.Label)];
        SelectedIndex = _choices.Select(choice => choice.Action).ToList().IndexOf(binding.Action);
    }

    public MouseButton Button { get; }

    public string Name { get; }

    public bool IsEditable { get; }

    public IReadOnlyList<string> ChoiceLabels { get; }

    [ObservableProperty]
    public partial int SelectedIndex { get; set; }

    // -1 comes from the menu while it is being filled: nothing was picked.
    partial void OnSelectedIndexChanged(int value)
    {
        if (value >= 0)
        {
            SendCommand.Execute(_choices[value].Action);
        }
    }

    [RelayCommand]
    private Task SendAsync(ButtonAction action)
    {
        if (!IsEditable || action == _stored || !ButtonActionChoices.CanAssign(action))
        {
            return Task.CompletedTask;
        }

        _stored = action;
        MouseButton button = Button;
        return _devices.ChangeMouseAsync(_snapshot, (driver, cancellationToken) => driver.SetButtonActionAsync(button, action, cancellationToken), CancellationToken.None);
    }
}

/// <summary>What each button of the active profile does; a menu per button lists only actions Mousy can send.</summary>
internal sealed class ButtonsViewModel : ISettingRow
{
    private ButtonsViewModel(IReadOnlyList<ButtonBinding> buttons, FeatureState state, DeviceSnapshot snapshot, DeviceService devices)
    {
        bool isEditable = state == FeatureState.Editable;
        Caption = isEditable ? "Pick what each button does; the choice is sent to the active profile at once." : DeviceText.ReadOnlyReasonOf(state);
        Rows = [.. buttons.Select(binding => new ButtonRowViewModel(binding, isEditable, snapshot, devices))];
    }

    public DeviceFeature Feature => DeviceFeature.ButtonRemap;

    public TileKind Kind => TileKind.Buttons;

    public string Name { get; } = DeviceText.NameOf(DeviceFeature.ButtonRemap);

    public IReadOnlyList<ButtonRowViewModel> Rows { get; }

    public string Caption { get; }

    /// <summary>Null when the mouse reported no button or the catalog does not list remapping for this device.</summary>
    public static ButtonsViewModel? For(DeviceSnapshot snapshot, DeviceService devices) =>
        snapshot.Mouse?.Buttons is { Count: > 0 } buttons && snapshot.Device.StateOf(DeviceFeature.ButtonRemap) is { } state
            ? new ButtonsViewModel(buttons, state, snapshot, devices)
            : null;
}
