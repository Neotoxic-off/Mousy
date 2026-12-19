using Mousy.Core;

namespace Mousy.Desktop.ViewModels;

/// <summary>One tile of a settings section on a device or receiver page; its feature places it (DeviceText.SectionOf).</summary>
internal interface ISettingRow : ITile
{
    DeviceFeature Feature { get; }
}

/// <summary>A hardware feature with what Mousy can do with it; on a device page, a row with the reason and no control.</summary>
internal sealed class FeatureViewModel(FeatureSupport feature, string reason) : ISettingRow
{
    public FeatureViewModel(FeatureSupport feature)
        : this(feature, DeviceText.ReasonOf(feature.State))
    {
    }

    public DeviceFeature Feature { get; } = feature.Feature;

    public TileKind Kind => TileKind.Feature;

    public string Name { get; } = DeviceText.NameOf(feature.Feature);

    /// <summary>Drives the state color; StateLabel carries the same meaning in text.</summary>
    public FeatureState State { get; } = feature.State;

    public string StateLabel { get; } = DeviceText.StateOf(feature.State);

    public string Reason { get; } = reason;

    public string AutomationName => $"{Name}, {StateLabel}. {Reason}";
}

/// <summary>A titled group of tiles: Performance, Sensor, Buttons, Power, and so on.</summary>
internal sealed class SettingSectionViewModel(string title, IReadOnlyList<ISettingRow> rows)
{
    public string Title { get; } = title;

    public IReadOnlyList<ISettingRow> Rows { get; } = rows;

    /// <summary>Groups rows by section, sections and rows in DeviceText's layout order.</summary>
    public static IReadOnlyList<SettingSectionViewModel> From(IEnumerable<ISettingRow> rows) =>
        [.. rows
            .OrderBy(row => DeviceText.OrderOf(row.Feature))
            .GroupBy(row => DeviceText.SectionOf(row.Feature))
            .Select(group => new SettingSectionViewModel(group.Key, [.. group]))];

    /// <summary>
    /// Each row the page has a control for, then a read-only row for every other feature of the device. An Editable
    /// feature without a control was not read (device asleep, setting not reported): its row says so.
    /// </summary>
    public static IReadOnlyList<ISettingRow> WithReadOnlyRows(IReadOnlyList<ISettingRow> controls, IEnumerable<FeatureSupport> features)
    {
        HashSet<DeviceFeature> shown = [.. controls.Select(row => row.Feature)];
        return
        [
            .. controls,
            .. features
                .Where(feature => !shown.Contains(feature.Feature))
                .Select(feature => new FeatureViewModel(feature, feature.State == FeatureState.Editable ? DeviceText.NotReadReason : DeviceText.ReasonOf(feature.State))),
        ];
    }
}
