using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>One onboard profile, a segment: a click switches the mouse to it; the active one is filled white.</summary>
internal sealed partial class ProfileViewModel : ObservableObject
{
    private readonly ProfilesViewModel _owner;

    public ProfileViewModel(int number, string name, bool isActive, ProfilesViewModel owner)
    {
        _owner = owner;
        Number = number;
        Name = name;
        IsActive = isActive;
    }

    public int Number { get; }

    /// <summary>What the mouse holds, or what was last sent to it.</summary>
    [ObservableProperty]
    public partial string Name { get; set; }

    [ObservableProperty]
    public partial bool IsActive { get; set; }

    [RelayCommand(CanExecute = nameof(CanSelect))]
    private Task SelectAsync() => _owner.SelectAsync(this);

    private bool CanSelect() => _owner.IsEditable;
}

/// <summary>The mouse's onboard profiles and the active one's name box. Each change goes to the mouse at once and is read back.</summary>
internal sealed partial class ProfilesViewModel : ObservableObject, ISettingRow
{
    private readonly DeviceSnapshot _snapshot;
    private readonly DeviceService _devices;
    private readonly ProfileStatus _status;

    private ProfilesViewModel(ProfileStatus status, FeatureState state, DeviceSnapshot snapshot, DeviceService devices)
    {
        _snapshot = snapshot;
        _devices = devices;
        _status = status;
        IsEditable = state == FeatureState.Editable;
        CanRename = IsEditable && status.Names.Count == status.Count;
        Caption = IsEditable ? "Click a profile to switch the mouse to it." : DeviceText.ReadOnlyReasonOf(state);
        Chips = [.. Enumerable.Range(1, status.Count).Select(number =>
            new ProfileViewModel(number, DeviceText.ProfileNameOf(status, number), number == status.Active, this))];
        NameText = Active?.Name ?? string.Empty;
    }

    public DeviceFeature Feature => DeviceFeature.Profiles;

    public TileKind Kind => TileKind.Profiles;

    public string Name { get; } = DeviceText.NameOf(DeviceFeature.Profiles);

    public IReadOnlyList<ProfileViewModel> Chips { get; }

    public string Caption { get; }

    public bool IsEditable { get; }

    /// <summary>The name box shows only when the mouse reports names and takes new ones.</summary>
    public bool CanRename { get; }

    /// <summary>The active profile's name being typed.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsNameValid))]
    public partial string NameText { get; set; }

    /// <summary>A name the mouse would refuse is never sent: the box turns red until it is fixed.</summary>
    public bool IsNameValid => _status.AcceptsName(NameText.Trim());

    private ProfileViewModel? Active => Chips.FirstOrDefault(chip => chip.IsActive);

    /// <summary>Null when the mouse reported no profiles or the catalog does not list them for this device.</summary>
    public static ProfilesViewModel? For(DeviceSnapshot snapshot, DeviceService devices) =>
        snapshot.Mouse?.Profiles is { } status && snapshot.Device.StateOf(DeviceFeature.Profiles) is { } state
            ? new ProfilesViewModel(status, state, snapshot, devices)
            : null;

    /// <summary>Enter or leaving the name box sends the typed name; x:Bind event target.</summary>
    public void CommitName() => RenameCommand.Execute(null);

    internal Task SelectAsync(ProfileViewModel profile)
    {
        if (profile.IsActive)
        {
            return Task.CompletedTask;
        }

        foreach (ProfileViewModel other in Chips)
        {
            other.IsActive = other == profile;
        }

        NameText = profile.Name;
        int number = profile.Number;
        return _devices.ChangeMouseAsync(_snapshot, (driver, cancellationToken) => driver.SetActiveProfileAsync(number, cancellationToken), CancellationToken.None);
    }

    [RelayCommand]
    private Task RenameAsync()
    {
        string name = NameText.Trim();
        if (!CanRename || Active is not { } active || !_status.AcceptsName(name) || name == active.Name)
        {
            return Task.CompletedTask;
        }

        // Set first: Enter then losing focus must not send the same name twice.
        active.Name = name;
        return _devices.ChangeMouseAsync(_snapshot, (driver, cancellationToken) => driver.SetProfileNameAsync(name, cancellationToken), CancellationToken.None);
    }
}
