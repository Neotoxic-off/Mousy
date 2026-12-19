namespace Mousy.Core.Protocols.Finalmouse;

/// <summary>
/// Finalmouse Ultralight X and Starlight X over output and input reports on usage page FF00. Read-only: no write is
/// validated on real hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class FinalmouseDriver : IMouseDriver
{
    // OpenMouse waits up to one second for the DPI and polling replies after wake/all (hid.ts lines 160-163).
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromSeconds(1);

    private readonly GuardedReportTransport _transport;
    private readonly FinalmouseModel _model;
    private readonly bool _isReceiver;

    /// <summary>isReceiver: the USB device is a receiver, not the mouse on its cable.</summary>
    internal FinalmouseDriver(IHidReportTransport transport, FinalmouseModel model, bool isReceiver)
    {
        _transport = new GuardedReportTransport(transport, new FinalmouseCommandPolicy());
        _model = model;
        _isReceiver = isReceiver;
    }

    /// <summary>The configuration collection: usage page FF00 with 64-byte output reports (hid.ts lines 65-79).</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == FinalmouseProtocol.UsagePage
            && collection.OutputReportLength == FinalmouseProtocol.ReportLength
            && collection.InputReportLength > 0;
    }

    // shortcut: the transport returns one reply per request, so each field sends its own wake/all and keeps one report
    // of the burst; read the whole burst from one request once a multi-reply exchange exists.
    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse is awake.
        if (await TryReadAsync(FinalmouseProtocol.Dpi, cancellationToken).ConfigureAwait(false) is not { } dpiReply)
        {
            return null;
        }

        int dpi = FinalmouseProtocol.DecodeUInt16(dpiReply.Payload);
        FinalmouseReply polling = await TryReadAsync(FinalmouseProtocol.PollingRate, cancellationToken).ConfigureAwait(false)
            ?? throw new DeviceNotRespondingException("Finalmouse did not report its polling rate: the mouse may be asleep or out of range.");
        FinalmouseReply? battery = await TryReadAsync(FinalmouseProtocol.Battery, cancellationToken).ConfigureAwait(false);
        FinalmouseReply? charging = await TryReadAsync(FinalmouseProtocol.Charging, cancellationToken).ConfigureAwait(false);
        FinalmouseReply? firmware = await TryReadAsync(FinalmouseProtocol.Firmware, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = _model.HasLiftOffAndMotionSync ? await ReadSettingsAsync(cancellationToken).ConfigureAwait(false) : [];
        return new MouseStatus(
            firmware is null ? null : FinalmouseProtocol.DecodeFirmware(firmware.Payload),
            FinalmouseProtocol.DecodeBattery(battery, charging),
            [new DpiStage(dpi, dpi)],
            ActiveDpiStage: 0,
            FinalmouseProtocol.DecodeUInt16(polling.Payload),
            _model.Limits,
            settings);
    }

    public Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_isReceiver ? new ReceiverStatus(null, null, []) : null);

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => ReadOnly();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => ReadOnly();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => ReadOnly();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => ReadOnly();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => ReadOnly();

    public void Dispose() => _transport.Dispose();

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: Finalmouse has not been validated on real hardware."));

    // Optional: a setting without a valid answer is left out.
    private async Task<IReadOnlyList<SettingStatus>> ReadSettingsAsync(CancellationToken cancellationToken)
    {
        List<SettingStatus> settings = [];
        FinalmouseReply? liftOff = await TryReadAsync(FinalmouseProtocol.LiftOffDistance, cancellationToken).ConfigureAwait(false);
        if (liftOff is not null && FinalmouseProtocol.DecodeLiftOff(liftOff.Payload) is { } tenths)
        {
            settings.Add(new SettingStatus(DeviceFeature.LiftOffDistance, tenths, FinalmouseProtocol.LiftOffChoices));
        }

        if (await TryReadAsync(FinalmouseProtocol.MotionSync, cancellationToken).ConfigureAwait(false) is { } motionSync)
        {
            settings.Add(new SettingStatus(DeviceFeature.MotionSync, FinalmouseProtocol.DecodeMotionSync(motionSync.Payload), FinalmouseProtocol.OffOn));
        }

        return settings;
    }

    /// <summary>The first input report answering the read; null when none came within the timeout.</summary>
    private async Task<FinalmouseReply?> TryReadAsync(FinalmouseRead read, CancellationToken cancellationToken)
    {
        byte[] request = FinalmouseProtocol.BuildRequest(_model.OutputReportId, read.Request);
        byte[]? report = await _transport.ExchangeAsync(
            request, candidate => FinalmouseProtocol.ParseReply(candidate, _model.InputReportId, read) is not null, ReplyTimeout, cancellationToken).ConfigureAwait(false);
        return report is null ? null : FinalmouseProtocol.ParseReply(report, _model.InputReportId, read);
    }
}
