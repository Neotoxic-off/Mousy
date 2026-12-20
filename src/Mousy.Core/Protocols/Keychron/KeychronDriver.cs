namespace Mousy.Core.Protocols.Keychron;

/// <summary>
/// Keychron mice on their cable, over output report 0xB3 and input report 0xB4 on usage page FFC1. Read-only: no write
/// is validated on real hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class KeychronDriver : IMouseDriver
{
    // OpenMouse waits 1200 ms for an answer (mouse-8k-hid.ts line 49).
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(1200);

    private readonly GuardedReportTransport _transport;
    private readonly KeychronModel _model;

    internal KeychronDriver(IHidReportTransport transport, KeychronModel model)
    {
        _transport = new GuardedReportTransport(transport, new KeychronCommandPolicy());
        _model = model;
    }

    /// <summary>The configuration collection: usage page FFC1, usage 1, with 64-byte output reports (mouse-8k-hid.ts lines 218-230).</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == KeychronProtocol.UsagePage
            && collection.Usage == KeychronProtocol.Usage
            && collection.OutputReportLength == KeychronProtocol.ReportLength
            && collection.InputReportLength > 0;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        if (await TryReadAsync(KeychronProtocol.Status, cancellationToken).ConfigureAwait(false) is not { } status)
        {
            return null;
        }

        byte[]? firmware = await TryReadAsync(KeychronProtocol.Firmware, cancellationToken).ConfigureAwait(false);
        return KeychronProtocol.DecodeStatus(status, _model, firmware is null ? null : KeychronProtocol.DecodeFirmware(firmware));
    }

    public Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken) => Task.FromResult<ReceiverStatus?>(null);

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => ReadOnly();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => ReadOnly();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => ReadOnly();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => ReadOnly();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => ReadOnly();

    public void Dispose() => _transport.Dispose();

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: Keychron mice have not been validated on real hardware."));

    /// <summary>The 0xB4 report answering the command; null when none came within the timeout.</summary>
    private Task<byte[]?> TryReadAsync(byte command, CancellationToken cancellationToken) =>
        _transport.ExchangeAsync(KeychronProtocol.BuildRequest(command), report => KeychronProtocol.IsReply(report, command), ReplyTimeout, cancellationToken);
}
