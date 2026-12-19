namespace Mousy.Desktop;

// Messages sent through CommunityToolkit.Mvvm's IMessenger, so view models never reference windows.
internal sealed record DevicesChangedMessage;

internal sealed record ShowMainWindowMessage;

internal sealed record ShowTrayFlyoutMessage;

internal sealed record QuitMessage;

internal sealed record OpenDeviceMessage(string DeviceId);
