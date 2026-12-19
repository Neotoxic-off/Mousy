using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>The device blocks shared by the home page and the tray flyout.</summary>
internal sealed partial class DevicesViewModel : ObservableRecipient, IRecipient<DevicesChangedMessage>
{
    private readonly DeviceService _devices;
    private readonly SynchronizationContext _uiContext;

    public DevicesViewModel(DeviceService devices, IMessenger messenger, SynchronizationContext uiContext)
        : base(messenger)
    {
        _devices = devices;
        _uiContext = uiContext;
        Reload();
        IsActive = true;
    }

    /// <summary>The home page blocks and tray flyout cards: a receiver sits inside its mouse's block instead of having its own.</summary>
    public ObservableCollection<HomeTileViewModel> HomeTiles { get; } = [];

    [ObservableProperty]
    public partial bool IsEmpty { get; set; }

    // DeviceService sends this from a worker thread.
    public void Receive(DevicesChangedMessage message) => _uiContext.Post(_ => Reload(), null);

    [RelayCommand]
    private Task RefreshAsync(CancellationToken cancellationToken) => _devices.RefreshAsync(cancellationToken);

    private void Reload()
    {
        HomeTiles.Clear();
        foreach (DeviceGroup group in DeviceGroups.From(_devices.Snapshots))
        {
            HomeTiles.Add(new HomeTileViewModel(group, _devices, Messenger));
        }

        IsEmpty = HomeTiles.Count == 0;
    }
}
