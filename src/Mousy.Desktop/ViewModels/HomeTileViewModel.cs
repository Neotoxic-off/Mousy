using System.Globalization;
using CommunityToolkit.Mvvm.Messaging;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>
/// One bento group of the home page. A mouse the app could read is a picture tile, a battery tile, a receiver (or link)
/// tile and DPI and polling chips sent at a click. Any other device is one full-width card.
/// </summary>
internal sealed class HomeTileViewModel
{
    private const string Unreadable = "—";

    public HomeTileViewModel(DeviceGroup group, DeviceService devices, IMessenger messenger)
    {
        ArgumentNullException.ThrowIfNull(group);
        DeviceSnapshot snapshot = group.Device;

        // A receiver left alone (its mouse is on a cable but unreadable) is shown as the receiver it is.
        Device = snapshot is { IsMouseOnCable: true, Receiver: { } own }
            ? new DeviceViewModel(snapshot, own, messenger)
            : new DeviceViewModel(snapshot, messenger);
        Receiver = group.ReceiverOwner is { Receiver: { } receiver } owner ? new DeviceViewModel(owner, receiver, messenger) : null;
        bool isBento = snapshot.Device.Kind == DeviceKind.Mouse && snapshot.Mouse is not null;
        TileKind[] kinds = isBento ? [TileKind.DevicePicture, TileKind.Battery, TileKind.Receiver, TileKind.QuickSettings] : [TileKind.DeviceCard];
        Tiles = [.. kinds.Select(kind => new HomeBentoTile(kind, this))];
        Connection = DeviceCatalog.Find(snapshot.Device.VendorId, snapshot.Device.ProductId)?.Connection switch
        {
            null or DeviceCatalog.WiredConnection => "Cable",
            { } wireless => wireless,
        };
        Firmware = DeviceText.FirmwareOf(snapshot);
        if (snapshot.Mouse is not { } mouse)
        {
            return;
        }

        // A mouse whose DPI and polling are write-only (SteelSeries) reports no stage and 0 Hz.
        bool hasDpi = mouse.DpiStages.Count > 0;
        ActiveDpi = hasDpi ? mouse.DpiStages[mouse.ActiveDpiStage].X.ToString(CultureInfo.InvariantCulture) : Unreadable;
        PollingRate = hasDpi ? mouse.PollingRateHz.ToString(CultureInfo.InvariantCulture) : Unreadable;
        BatteryText = mouse.Battery.Percent is { } percent ? string.Format(CultureInfo.InvariantCulture, "{0}%", percent) : "Unknown";
        BatteryState = mouse.Battery.IsCharging ? "Charging" : "On battery";
        if (snapshot.Device.Support == DeviceSupport.Supported)
        {
            QuickSettings = new MouseSettingsViewModel(snapshot, mouse, devices);
        }
    }

    public string ActiveDpi { get; } = string.Empty;

    public string PollingRate { get; } = string.Empty;

    public string BatteryText { get; } = string.Empty;

    public string BatteryState { get; } = string.Empty;

    public DeviceViewModel Device { get; }

    /// <summary>The mouse's receiver, shown as one block of its bento; null for a mouse plugged without one.</summary>
    public DeviceViewModel? Receiver { get; }

    public bool HasReceiver => Receiver is not null;

    public bool HasNoReceiver => Receiver is null;

    /// <summary>DPI stages and polling rates, only for a mouse whose writes are validated.</summary>
    public MouseSettingsViewModel? QuickSettings { get; }

    public bool HasQuickSettings => QuickSettings is not null;

    public bool HasNoQuickSettings => QuickSettings is null;

    /// <summary>The tiles of this device's bento group, in packing order.</summary>
    public IReadOnlyList<HomeBentoTile> Tiles { get; }

    public string Connection { get; }

    public string Firmware { get; }
}

/// <summary>One tile of a device's home bento; its kind picks the part of the device it shows.</summary>
internal sealed class HomeBentoTile(TileKind kind, HomeTileViewModel group) : ITile
{
    public TileKind Kind { get; } = kind;

    public HomeTileViewModel Group { get; } = group;
}
