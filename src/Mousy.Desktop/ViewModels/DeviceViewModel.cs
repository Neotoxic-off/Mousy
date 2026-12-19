using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>Read-only device tile for the home page, the tray flyout and the widget; Open shows its page.</summary>
internal sealed partial class DeviceViewModel
{
    private readonly IMessenger _messenger;

    public DeviceViewModel(DeviceSnapshot snapshot, IMessenger messenger)
    {
        _messenger = messenger;
        DetectedDevice device = snapshot.Device;
        Id = device.Id;
        KindLabel = DeviceText.KindOf(device.Kind);
        Name = device.Name;
        Glyph = DeviceText.GlyphOf(device.Kind);
        Picture = DevicePictures.Of(device.Name);
        Status = DeviceText.StatusOf(device.Support, device.Id);
        BatteryPercent = snapshot.Mouse?.Battery.Percent ?? -1;
        IsCharging = snapshot.Mouse?.Battery.IsCharging ?? false;
        Summary = snapshot.Mouse is { } mouse ? DeviceText.SettingsSummaryOf(mouse) : DeviceText.FirmwareOf(snapshot);
        Details = string.Join("\n", new[]
        {
            snapshot.Mouse is { } status ? DeviceText.MouseSummaryOf(status) : null,
            DeviceText.FirmwareOf(snapshot),
            snapshot.Problem,
        }.OfType<string>());
        Problem = snapshot.Problem ?? string.Empty;
        AutomationName = string.Join(", ", new[] { $"{KindLabel} {device.Name}", Status, Details }.Where(part => part.Length > 0));
    }

    /// <summary>The tile of a mouse's wireless receiver, next to the mouse's own; its problems are shown on the mouse tile.</summary>
    public DeviceViewModel(DeviceSnapshot snapshot, ReceiverStatus receiver, IMessenger messenger)
    {
        _messenger = messenger;
        DetectedDevice device = snapshot.Device;
        Id = ReceiverPageViewModel.KeyOf(device);
        KindLabel = "Receiver";
        Name = device.Name;
        Glyph = DeviceText.ReceiverGlyph;
        Picture = DevicePictures.OfReceiver(device.Name);
        Status = DeviceText.StatusOf(device.Support, device.Id);
        BatteryPercent = -1;
        Summary = $"Mouse: {DeviceText.MouseLinkOf(snapshot)}";
        Details = string.Join("\n", DeviceText.ReceiverFirmwareOf(receiver), $"Paired with {DeviceText.PairedMouseOf(snapshot)}", Summary);
        Problem = string.Empty;
        AutomationName = string.Join(", ", $"{KindLabel} {device.Name}", Status, Details);
    }

    public string Id { get; }

    public string Name { get; }

    public string Glyph { get; }

    /// <summary>Product picture, or null to show the glyph.</summary>
    public Uri? Picture { get; }

    public bool HasPicture => Picture is not null;

    public bool HasNoPicture => Picture is null;

    public string KindLabel { get; }

    public string Status { get; }

    /// <summary>-1 when the device reports no battery level.</summary>
    public int BatteryPercent { get; }

    public bool IsCharging { get; }

    public bool HasBattery => BatteryPercent >= 0;

    /// <summary>Active DPI and polling rate for a read mouse, the firmware line otherwise.</summary>
    public string Summary { get; }

    /// <summary>Every line the widget card shows.</summary>
    public string Details { get; }

    public string Problem { get; }

    public bool HasProblem => Problem.Length > 0;

    public string AutomationName { get; }

    [RelayCommand]
    private void Open() => _ = _messenger.Send(new OpenDeviceMessage(Id));
}
