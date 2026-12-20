namespace Mousy.Core.Protocols.Asus;

/// <summary>
/// ASUS ROG and TUF mice over output and input report 0 on usage page FF01. Read-only: no write is validated on real
/// hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class AsusDriver : IMouseDriver
{
    // OpenMouse waits up to one second for each reply (hid.ts line 77).
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(1);

    private readonly GuardedReportTransport _transport;
    private readonly AsusModel _model;

    internal AsusDriver(IHidReportTransport transport, AsusModel model)
    {
        _transport = new GuardedReportTransport(transport, new AsusCommandPolicy());
        _model = model;
    }

    /// <summary>The configuration collection: usage page FF01 with 64-byte report 0 both ways (index.ts lines 33-39).</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == AsusProtocol.UsagePage
            && collection.OutputReportLength == AsusProtocol.ReportLength
            && collection.InputReportLength == AsusProtocol.ReportLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse is awake.
        if (await TryReadAsync(AsusProtocol.Settings, cancellationToken).ConfigureAwait(false) is not { } settings)
        {
            return null;
        }

        byte[]? separateXy = _model.HasSeparateXyDpi ? await ReadAsync(AsusProtocol.SeparateXyDpi, cancellationToken).ConfigureAwait(false) : null;
        byte[] profile = await ReadAsync(AsusProtocol.Profile, cancellationToken).ConfigureAwait(false);
        byte[]? power = _model.HasBattery ? await TryReadAsync(AsusProtocol.Power, cancellationToken).ConfigureAwait(false) : null;
        return new MouseStatus(
            _model.HasFirmwareInProfile ? AsusProtocol.DecodeFirmware(profile) : null,
            power is null ? new BatteryStatus(null, IsCharging: false) : AsusProtocol.DecodeBattery(power),
            AsusProtocol.DecodeDpiStages(_model, settings, separateXy),
            AsusProtocol.DecodeActiveStage(_model, profile),
            AsusProtocol.DecodePollingRate(_model, settings),
            _model.Limits,
            AsusProtocol.DecodeSettings(_model, settings, power));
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
        Task.FromException(new CommandRejectedException("Writes are disabled: ASUS mice have not been validated on real hardware."));

    private async Task<byte[]> ReadAsync(AsusRead read, CancellationToken cancellationToken) =>
        await TryReadAsync(read, cancellationToken).ConfigureAwait(false)
        ?? throw new DeviceNotRespondingException($"{_model.Name} did not answer read {Convert.ToHexString(read.Command)}: the mouse may be asleep or out of range.");

    /// <summary>The reply payload; null when the mouse answered FF AA or nothing came within the timeout.</summary>
    private async Task<byte[]?> TryReadAsync(AsusRead read, CancellationToken cancellationToken)
    {
        byte[]? report = await _transport.ExchangeAsync(
            AsusProtocol.BuildRequest(read), candidate => AsusProtocol.IsAsleep(candidate) || AsusProtocol.ParseReply(candidate, read) is not null, ReplyTimeout, cancellationToken)
            .ConfigureAwait(false);
        return report is null ? null : AsusProtocol.ParseReply(report, read);
    }
}
