using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>Current page (home, a device, the catalog), tray and window commands; App turns the messages into windows.</summary>
internal sealed partial class ShellViewModel : ObservableRecipient, IRecipient<DevicesChangedMessage>, IRecipient<OpenDeviceMessage>
{
    private readonly DeviceService _deviceService;
    private readonly SynchronizationContext _uiContext;
    private readonly HomePageViewModel _home;
    private readonly SupportedDevicesPageViewModel _supported = new();
    private IReadOnlyList<PageViewModel> _devicePages = [];

    public ShellViewModel(DevicesViewModel devices, DeviceService deviceService, IMessenger messenger, SynchronizationContext uiContext)
        : base(messenger)
    {
        Devices = devices;
        _deviceService = deviceService;
        _uiContext = uiContext;
        _home = new HomePageViewModel(devices);
        SelectedPage = _home;
        RebuildPages();
        IsActive = true;
    }

    public DevicesViewModel Devices { get; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoHome), nameof(CanShowSupported))]
    [NotifyCanExecuteChangedFor(nameof(GoHomeCommand))]
    public partial PageViewModel SelectedPage { get; set; }

    public bool CanGoHome => SelectedPage != _home;

    public bool CanShowSupported => SelectedPage != _supported;

    // DeviceService sends this from a worker thread.
    public void Receive(DevicesChangedMessage message) => _uiContext.Post(_ => RebuildPages(), null);

    // Sent by a device tile, on the UI thread; from the tray flyout it also brings the window up.
    public void Receive(OpenDeviceMessage message)
    {
        SelectedPage = _devicePages.FirstOrDefault(page => page.Key == message.DeviceId) ?? SelectedPage;
        _ = Messenger.Send(new ShowMainWindowMessage());
    }

    [RelayCommand(CanExecute = nameof(CanGoHome))]
    private void GoHome() => SelectedPage = _home;

    [RelayCommand]
    private void ShowSupported() => SelectedPage = _supported;

    [RelayCommand]
    private void ShowMainWindow() => _ = Messenger.Send(new ShowMainWindowMessage());

    [RelayCommand]
    private void ShowTrayFlyout()
    {
        Devices.RefreshCommand.Execute(null);
        _ = Messenger.Send(new ShowTrayFlyoutMessage());
    }

    [RelayCommand]
    private void Quit() => _ = Messenger.Send(new QuitMessage());

    private void RebuildPages()
    {
        string selectedKey = SelectedPage.Key;
        _devicePages = [.. _deviceService.Snapshots.SelectMany(PagesFor)];
        if (SelectedPage is DevicePageViewModel or ReceiverPageViewModel)
        {
            // An unplugged device sends its page back home.
            SelectedPage = _devicePages.FirstOrDefault(page => page.Key == selectedKey) ?? _home;
        }
    }

    // A receiver page holds nothing being typed, so it is simply rebuilt.
    private IEnumerable<PageViewModel> PagesFor(DeviceSnapshot snapshot) => snapshot switch
    {
        { Receiver: { } receiver, IsMouseOnCable: true } => [new ReceiverPageViewModel(snapshot, receiver, _deviceService)],
        { Receiver: { } receiver } => [PageFor(snapshot), new ReceiverPageViewModel(snapshot, receiver, _deviceService)],
        _ => [PageFor(snapshot)],
    };

    // A page whose device changed only in battery is kept, so a DPI value being typed there is not lost.
    private DevicePageViewModel PageFor(DeviceSnapshot snapshot)
    {
        DevicePageViewModel? shown = _devicePages.OfType<DevicePageViewModel>().FirstOrDefault(page => page.Key == snapshot.Device.Id);
        if (shown is null || !shown.Snapshot.SameExceptBattery(snapshot))
        {
            return new DevicePageViewModel(snapshot, _deviceService, Messenger);
        }

        shown.ShowBattery(snapshot);
        return shown;
    }
}
