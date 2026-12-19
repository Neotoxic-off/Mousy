using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>
/// One DPI stage: a click makes it the mouse's active stage; its value is set with a slider or typed in a number box.
/// The slider only stops on allowed values; a typed value out of range or off step is rejected, never adjusted.
/// </summary>
internal sealed partial class DpiStageViewModel : ObservableObject
{
    private readonly DpiStagesViewModel _owner;

    public DpiStageViewModel(int index, int dpi, bool isActive, DpiStagesViewModel owner)
    {
        _owner = owner;
        Index = index;
        Label = string.Format(CultureInfo.InvariantCulture, "Stage {0}", index + 1);
        EditName = string.Format(CultureInfo.InvariantCulture, "Stage {0} DPI", index + 1);
        IsSelected = isActive;
        StoredDpi = dpi;
        Dpi = dpi;
    }

    public int Index { get; }

    public string Label { get; }

    public string EditName { get; }

    public double MinDpi => _owner.Limits.MinDpi;

    public double MaxDpi => _owner.Limits.MaxDpi;

    public double DpiStep => _owner.Limits.DpiStep;

    /// <summary>What the mouse holds, or what was last sent to it.</summary>
    public int StoredDpi { get; private set; }

    /// <summary>The stage the mouse uses: filled white on the home page, the checked one on the device page.</summary>
    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>The slider's value: always an allowed DPI.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(DpiText), nameof(IsValid))]
    public partial double Dpi { get; set; }

    /// <summary>The number box's value; it becomes Dpi only when the mouse accepts it.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsValid))]
    public partial double TypedDpi { get; set; }

    public string DpiText => Dpi.ToString(CultureInfo.InvariantCulture);

    /// <summary>False while the typed value is rejected: the box turns red and nothing is sent.</summary>
    public bool IsValid => TypedDpi.Equals(Dpi);

    partial void OnDpiChanged(double value) => TypedDpi = value;

    // Dpi itself syncs this box: only a different value was typed.
    partial void OnTypedDpiChanged(double value)
    {
        if (value.Equals(Dpi) || !_owner.Accepts(value))
        {
            return;
        }

        Dpi = value;
        _owner.WriteStagesCommand.Execute(null);
    }

    internal void MarkSent(int dpi) => StoredDpi = dpi;

    /// <summary>Slider released (pointer or key): sends the stages if this one changed.</summary>
    [RelayCommand]
    private void Commit() => _owner.WriteStagesCommand.Execute(null);

    [RelayCommand]
    private Task SelectAsync() => _owner.SelectStageAsync(this);
}

/// <summary>The DPI stages of a validated mouse, as one group of rows. Every change goes to the mouse at once and is read back.</summary>
internal sealed partial class DpiStagesViewModel : ObservableObject, ISettingRow
{
    private readonly DeviceSnapshot _snapshot;
    private readonly DeviceService _devices;

    public DpiStagesViewModel(DeviceSnapshot snapshot, MouseStatus mouse, DeviceService devices)
    {
        _snapshot = snapshot;
        _devices = devices;
        Limits = mouse.Limits;
        Caption = string.Format(
            CultureInfo.InvariantCulture,
            "{0} to {1} DPI in steps of {2}. Check a stage to make it active; a value is sent when you release the slider or press Enter.",
            Limits.MinDpi,
            Limits.MaxDpi,
            Limits.DpiStep);
        Stages = [.. mouse.DpiStages.Select((stage, index) => new DpiStageViewModel(index, stage.X, index == mouse.ActiveDpiStage, this))];
    }

    public DeviceFeature Feature => DeviceFeature.DpiStages;

    public TileKind Kind => TileKind.DpiStages;

    public string Name { get; } = DeviceText.NameOf(DeviceFeature.DpiStages);

    public string Caption { get; }

    public MouseLimits Limits { get; }

    public IReadOnlyList<DpiStageViewModel> Stages { get; }

    internal bool Accepts(double dpi) =>
        double.IsInteger(dpi) && dpi >= Limits.MinDpi && dpi <= Limits.MaxDpi && dpi % Limits.DpiStep == 0;

    internal Task SelectStageAsync(DpiStageViewModel stage)
    {
        foreach (DpiStageViewModel other in Stages)
        {
            other.IsSelected = other == stage;
        }

        return _devices.ChangeMouseAsync(_snapshot, (driver, cancellationToken) => driver.SetActiveDpiStageAsync(stage.Index, cancellationToken), CancellationToken.None);
    }

    // Only allowed values reach Dpi; checked again so a value the slider was given before its range is never sent.
    [RelayCommand]
    private Task WriteStagesAsync()
    {
        if (!Stages.All(stage => Accepts(stage.Dpi)) || Stages.All(stage => stage.Dpi.Equals(stage.StoredDpi)))
        {
            return Task.CompletedTask;
        }

        int[] dpis = [.. Stages.Select(stage => (int)stage.Dpi)];

        // Marked first: a key and a pointer release must not send the same table twice.
        foreach ((DpiStageViewModel stage, int dpi) in Stages.Zip(dpis))
        {
            stage.MarkSent(dpi);
        }

        return _devices.ChangeMouseAsync(_snapshot, (driver, cancellationToken) => driver.SetDpiStagesAsync(dpis, cancellationToken), CancellationToken.None);
    }
}

/// <summary>DPI stages, polling rate and the other settings of a validated mouse: rows of its page, chips on the home page and tray.</summary>
internal sealed class MouseSettingsViewModel
{
    public MouseSettingsViewModel(DeviceSnapshot snapshot, MouseStatus mouse, DeviceService devices)
    {
        Dpi = new DpiStagesViewModel(snapshot, mouse, devices);
        Polling = new SegmentedSettingViewModel(
            new SettingStatus(DeviceFeature.PollingRate, mouse.PollingRateHz, mouse.Limits.PollingRatesHz),
            DeviceText.PollingLabelOf,
            hertz => devices.ChangeMouseAsync(snapshot, (driver, cancellationToken) => driver.SetPollingRateAsync(hertz, cancellationToken), CancellationToken.None));
        Editors = SettingEditorViewModel.For(mouse.Settings, snapshot, devices);
        Rows = [Dpi, Polling, .. Editors];
    }

    public DpiStagesViewModel Dpi { get; }

    /// <summary>Hz values, "1K" style from 1000 up so they stay short.</summary>
    public SegmentedSettingViewModel Polling { get; }

    /// <summary>One editor per Editable setting the mouse reported.</summary>
    public IReadOnlyList<SettingEditorViewModel> Editors { get; }

    public IReadOnlyList<ISettingRow> Rows { get; }
}
