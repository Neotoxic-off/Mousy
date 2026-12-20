namespace Mousy.Core.Protocols.HyperX;

/// <summary>
/// HyperX Pulsefire Haste 2 S and Haste 2 Wireless over NGENUITY 3.x numbered reports. Read-only: no write is validated
/// on real hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class HyperXDriver : IMouseDriver
{
    // OpenMouse waits up to 600 ms for each reply (universal-hid.ts line 60).
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(600);

    private readonly GuardedReportTransport _transport;

    internal HyperXDriver(IHidReportTransport transport)
    {
        _transport = new GuardedReportTransport(transport, new HyperXCommandPolicy());
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse is awake: a sleeping mouse behind its receiver does not answer.
        if (await TryReadAsync(HyperXProtocol.DpiTable, cancellationToken).ConfigureAwait(false) is not { } dpiReply)
        {
            return null;
        }

        HyperXDpiTable table = HyperXProtocol.DecodeDpiTable(dpiReply);
        byte[]? info = await TryReadAsync(HyperXProtocol.DeviceInfo, cancellationToken).ConfigureAwait(false);
        byte[]? battery = await TryReadAsync(HyperXProtocol.Battery, cancellationToken).ConfigureAwait(false);
        return new MouseStatus(
            info is null ? null : HyperXProtocol.DecodeFirmware(info),
            battery is null ? new BatteryStatus(null, IsCharging: false) : HyperXProtocol.DecodeBattery(battery),
            table.Stages,
            table.ActiveStage,
            table.PollingRateHz,
            HyperXProtocol.Limits,
            []);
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

    /// <summary>The configuration collection of this model, with 64-byte output reports (universal-hid.ts lines 78-91, 125-130).</summary>
    internal static bool IsConfigInterface(HidInterfaceInfo collection, HyperXModel model) =>
        collection.UsagePage == model.UsagePage
        && collection.Usage == model.Usage
        && collection.OutputReportLength == HyperXProtocol.ReportLength
        && collection.InputReportLength > 0;

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: HyperX mice have not been validated on real hardware."));

    /// <summary>The reply without its report id; null when none came within the timeout.</summary>
    private async Task<byte[]?> TryReadAsync(HyperXRead read, CancellationToken cancellationToken)
    {
        byte[]? report = await _transport.ExchangeAsync(
            HyperXProtocol.BuildRequest(read), candidate => HyperXProtocol.ParseReply(candidate, read) is not null, ReplyTimeout, cancellationToken)
            .ConfigureAwait(false);
        return report is null ? null : HyperXProtocol.ParseReply(report, read);
    }
}
