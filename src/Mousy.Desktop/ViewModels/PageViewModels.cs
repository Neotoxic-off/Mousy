using System.Diagnostics.CodeAnalysis;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>An entry of the navigation pane. Key survives a refresh, so the selection can be kept.</summary>
internal abstract class PageViewModel(string key, string title, string glyph) : ObservableObject
{
    public string Key { get; } = key;

    public string Title { get; } = title;

    public string Glyph { get; } = glyph;
}

internal sealed class HomePageViewModel(DevicesViewModel devices) : PageViewModel("home", "Devices", "\uE80F")
{
    public DevicesViewModel Devices { get; } = devices;
}

internal sealed class SupportedDevicesPageViewModel() : PageViewModel("supported", "Supported devices", "\uE8FD")
{
    /// <summary>One section per brand, by brand name; in each, one entry per model, validated models first.</summary>
    public IReadOnlyList<CatalogBrandViewModel> Brands { get; } =
    [
        .. DeviceCatalog.All
            .GroupBy(device => device.Name)
            .Select(model => new CatalogEntryViewModel([.. model]))
            .GroupBy(entry => entry.Brand)
            .OrderBy(brand => brand.Key, StringComparer.CurrentCultureIgnoreCase)
            .Select(brand => new CatalogBrandViewModel(
                brand.Key,
                [.. brand.OrderByDescending(entry => entry.IsValidated).ThenBy(entry => entry.Name, StringComparer.CurrentCulture)])),
    ];
}

internal sealed class CatalogBrandViewModel(string brand, IReadOnlyList<CatalogEntryViewModel> entries)
{
    public string Brand { get; } = brand;

    public string Count { get; } = entries.Count == 1 ? "1 model" : $"{entries.Count} models";

    public IReadOnlyList<CatalogEntryViewModel> Entries { get; } = entries;
}

/// <summary>A model and its USB ids, one per link; features come from its best-validated link.</summary>
internal sealed class CatalogEntryViewModel
{
    public CatalogEntryViewModel(IReadOnlyList<KnownDevice> links)
    {
        KnownDevice best = links.OrderBy(link => link.Support).First();
        Name = best.Name;
        Brand = DeviceCatalog.BrandOf(best.VendorId);
        Glyph = DeviceText.GlyphOf(best.Kind);
        Picture = DevicePictures.Of(best.Name);
        IsValidated = best.Support == DeviceSupport.Supported;
        Description = $"{DeviceText.KindOf(best.Kind)} · {(IsValidated ? "Supported" : "Read-only until tested on real hardware")}";
        Links = string.Join("\n", links.Select(link => $"{link.Connection}: {link.Id}, {(link.Support == DeviceSupport.Supported ? "validated" : "not validated")}"));
        Features = [.. best.Features.Select(feature => new FeatureViewModel(feature))];
    }

    public string Name { get; }

    public string Brand { get; }

    public string Glyph { get; }

    /// <summary>Product picture, or null to show the glyph.</summary>
    public Uri? Picture { get; }

    public bool HasPicture => Picture is not null;

    public bool HasNoPicture => Picture is null;

    public bool IsValidated { get; }

    public string Description { get; }

    /// <summary>One line per USB id: connection, id and whether it was validated.</summary>
    public string Links { get; }

    public IReadOnlyList<FeatureViewModel> Features { get; }
}

/// <summary>Everything Mousy knows about one plugged-in device: a hero with picture and battery, the editors, then the other features.</summary>
internal sealed partial class DevicePageViewModel : PageViewModel
{
    private readonly IMessenger _messenger;

    public DevicePageViewModel(DeviceSnapshot snapshot, DeviceService devices, IMessenger messenger)
        : base(snapshot.Device.Id, snapshot.Device.Name, DeviceText.GlyphOf(snapshot.Device.Kind))
    {
        _messenger = messenger;
        DetectedDevice device = snapshot.Device;
        HasReceiver = snapshot.Receiver is not null;
        KindLabel = DeviceText.KindOf(device.Kind);
        Status = DeviceText.StatusOf(device.Support, device.Id);
        IsSupported = device.Support == DeviceSupport.Supported;
        Firmware = DeviceText.FirmwareOf(snapshot);
        Picture = DevicePictures.Of(device.Name);
        ShowBattery(snapshot);
        HasBattery = snapshot.Mouse is not null;
        Problem = snapshot.Problem ?? string.Empty;
        ReadOnlyNotice = device.Support == DeviceSupport.ReadOnly
            ? "Changes are off until this model is validated on real hardware. Every feature below shows why."
            : string.Empty;

        // Every feature is a row of its section: a control when Mousy can change it, else the reason it cannot.
        // The receiver's own features are on its page.
        IReadOnlyList<ISettingRow> rows = SettingSectionViewModel.WithReadOnlyRows(ControlsFor(snapshot, devices), device.Features);
        Sections = SettingSectionViewModel.From(rows.Where(row => !(HasReceiver && DeviceText.IsReceiverFeature(row.Feature))));
    }

    public bool HasReceiver { get; }

    public string KindLabel { get; }

    public string Status { get; }

    public bool IsSupported { get; }

    public string Firmware { get; }

    /// <summary>Product picture, or null to show the glyph.</summary>
    public Uri? Picture { get; }

    public bool HasPicture => Picture is not null;

    public bool HasNoPicture => Picture is null;

    /// <summary>The reading on screen.</summary>
    public DeviceSnapshot Snapshot { get; private set; }

    /// <summary>-1 when the device reports no battery level.</summary>
    [ObservableProperty]
    public partial int BatteryPercent { get; private set; }

    [ObservableProperty]
    public partial bool IsCharging { get; private set; }

    public bool HasBattery { get; }

    public string Problem { get; }

    public bool HasProblem => Problem.Length > 0;

    public string ReadOnlyNotice { get; }

    public bool HasReadOnlyNotice => ReadOnlyNotice.Length > 0;

    /// <summary>Performance, Sensor, Buttons, Power (or a keyboard's sections), each a card of rows.</summary>
    public IReadOnlyList<SettingSectionViewModel> Sections { get; }

    public bool HasNoKnownFeatures => Sections.Count == 0;

    /// <summary>Takes a new reading whose only change is the battery, so a DPI value being typed is kept.</summary>
    [MemberNotNull(nameof(Snapshot))]
    public void ShowBattery(DeviceSnapshot snapshot)
    {
        Snapshot = snapshot;
        BatteryPercent = snapshot.Mouse?.Battery.Percent ?? -1;
        IsCharging = snapshot.Mouse?.Battery.IsCharging ?? false;
    }

    [RelayCommand]
    private void OpenReceiver() => _ = _messenger.Send(new OpenDeviceMessage(ReceiverPageViewModel.KeyOf(Snapshot.Device)));

    // DPI, polling and settings of a validated mouse, only where Editable; profiles and buttons also read-only, with the reason.
    private static IReadOnlyList<ISettingRow> ControlsFor(DeviceSnapshot snapshot, DeviceService devices)
    {
        IEnumerable<ISettingRow> settings = snapshot is { Mouse: { } mouse, Device.Support: DeviceSupport.Supported }
            ? new MouseSettingsViewModel(snapshot, mouse, devices).Rows.Where(row => snapshot.Device.StateOf(row.Feature) == FeatureState.Editable)
            : [];
        ISettingRow?[] groups = [ProfilesViewModel.For(snapshot, devices), ButtonsViewModel.For(snapshot, devices)];
        return [.. settings, .. groups.OfType<ISettingRow>()];
    }
}

/// <summary>The wireless receiver of a mouse: firmware, paired mouse, whether the mouse answers, and its screen settings.</summary>
internal sealed class ReceiverPageViewModel : PageViewModel
{
    public ReceiverPageViewModel(DeviceSnapshot snapshot, ReceiverStatus receiver, DeviceService devices)
        : base(KeyOf(snapshot.Device), snapshot.Device.Name, DeviceText.ReceiverGlyph)
    {
        Firmware = DeviceText.ReceiverFirmwareOf(receiver);
        Picture = DevicePictures.OfReceiver(snapshot.Device.Name);
        PairedMouse = $"Paired with {DeviceText.PairedMouseOf(snapshot)}";
        MouseLink = $"Mouse: {DeviceText.MouseLinkOf(snapshot)}";
        IsMouseConnected = snapshot is { Mouse: not null, IsMouseAsleep: false };

        // The link chip already says the mouse sleeps; any other problem (a failed write) is shown.
        Problem = snapshot.IsMouseAsleep ? string.Empty : snapshot.Problem ?? string.Empty;
        Sections = SettingSectionViewModel.From(SettingSectionViewModel.WithReadOnlyRows(
            SettingEditorViewModel.For(receiver.Settings, snapshot, devices),
            snapshot.Device.Features.Where(feature => DeviceText.IsReceiverFeature(feature.Feature))));
    }

    public string KindLabel { get; } = "Receiver";

    public string Firmware { get; }

    /// <summary>Receiver picture, or null to show the glyph.</summary>
    public Uri? Picture { get; }

    public bool HasPicture => Picture is not null;

    public bool HasNoPicture => Picture is null;

    public string PairedMouse { get; }

    public string MouseLink { get; }

    public bool IsMouseConnected { get; }

    public string Problem { get; }

    public bool HasProblem => Problem.Length > 0;

    /// <summary>The receiver screen settings: a control each when Editable, else the reason.</summary>
    public IReadOnlyList<SettingSectionViewModel> Sections { get; }

    public static string KeyOf(DetectedDevice device) => $"{device.Id}/receiver";
}
