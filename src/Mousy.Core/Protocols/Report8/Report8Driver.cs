namespace Mousy.Core.Protocols.Report8;

// Read order ported from OpenMouse mouse-protocol (AGPL-3.0, commit 69cc6b9d), src/drivers/gwolves/hid.ts readStatus and
// src/drivers/pulsar/pulsar-hid.ts readStatus, without their handshake (0x01) and host-control (0x03) commands.

/// <summary>
/// "Report-8 flash" mice (Pulsar, VXE, G-Wolves): output and input report 0x08 on a vendor-defined collection, settings
/// read from the mouse's flash. Read-only until validated on real hardware: every Set method refuses without sending
/// anything, and the command policy forbids every write.
/// </summary>
public sealed class Report8Driver : IMouseDriver
{
    private const string ReadOnlyReason = "Writes are disabled: report-8 flash mice have not been validated on real hardware.";

    // OpenMouse's Pulsar client gives up on a reply after 1.2 s.
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(1200);

    private readonly GuardedReportTransport _transport;
    private readonly Report8Model _model;
    private readonly bool _isReceiver;
    private readonly SemaphoreSlim _oneReadAtATime = new(1, 1);

    /// <summary>isReceiver: the USB device is a receiver, whose own firmware can be read.</summary>
    internal Report8Driver(IHidReportTransport transport, Report8Model model, bool isReceiver)
    {
        _transport = new GuardedReportTransport(transport, new Report8CommandPolicy());
        _model = model;
        _isReceiver = isReceiver;
    }

    /// <summary>The configuration collection: vendor-defined, 16-byte input and output reports after report ID 0x08.</summary>
    public static bool IsConfigCollection(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.IsVendorDefined
            && collection.InputReportLength == Report8Protocol.ReportLength
            && collection.OutputReportLength == Report8Protocol.ReportLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        await _oneReadAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await ReadMouseAsync(cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = _oneReadAtATime.Release();
        }
    }

    public async Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken)
    {
        if (!_isReceiver)
        {
            return null;
        }

        byte[]? firmware = await TryReadAsync(Report8Protocol.BuildRequest(Report8Protocol.ReadReceiverFirmware), cancellationToken).ConfigureAwait(false);
        return new ReceiverStatus(firmware is null ? null : Report8Protocol.DecodeFirmware(firmware), null, []);
    }

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => Refuse();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => Refuse();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => Refuse();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => Refuse();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => Refuse();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => Refuse();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => Refuse();

    public void Dispose()
    {
        _transport.Dispose();
        _oneReadAtATime.Dispose();
    }

    private static Task Refuse() => Task.FromException(new CommandRejectedException(ReadOnlyReason));

    private async Task<MouseStatus?> ReadMouseAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse answers at all: a sleeping mouse gives no accepted reply.
        if (await TryReadAsync(Report8Protocol.BuildFlashRead(Report8Protocol.SystemRow), cancellationToken).ConfigureAwait(false) is not { } system)
        {
            return null;
        }

        int pollingRate = Report8Protocol.CheckedByte(system, 0) is { } code && Report8Protocol.DecodePollingRate(code) is { } hertz
            ? hertz
            : throw new InvalidDataException($"Report-8 polling rate {Convert.ToHexString(system, 0, 2)} is unknown.");
        int stageCount = Report8Protocol.CheckedByte(system, 2) is { } count and >= 1 and <= Report8Protocol.MaxDpiStages
            ? count
            : throw new InvalidDataException($"Report-8 DPI stage count {Convert.ToHexString(system, 2, 2)} is outside 1 to {Report8Protocol.MaxDpiStages}.");
        int activeStage = Report8Protocol.CheckedByte(system, 4) is { } active && active < stageCount
            ? active
            : throw new InvalidDataException($"Report-8 active DPI stage {Convert.ToHexString(system, 4, 2)} is outside the {stageCount} stages.");

        IReadOnlyList<DpiStage> stages = await ReadDpiStagesAsync(stageCount, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = await ReadSettingsAsync(cancellationToken).ConfigureAwait(false);
        byte[]? battery = await TryReadAsync(Report8Protocol.BuildRequest(Report8Protocol.ReadBattery), cancellationToken).ConfigureAwait(false);
        byte[]? firmware = await TryReadAsync(Report8Protocol.BuildRequest(Report8Protocol.ReadFirmware), cancellationToken).ConfigureAwait(false);
        return new MouseStatus(
            firmware is null ? null : Report8Protocol.DecodeFirmware(firmware),
            battery is null ? new BatteryStatus(null, false) : Report8Protocol.DecodeBattery(battery),
            stages, activeStage, pollingRate, _model.Limits, settings);
    }

    private async Task<IReadOnlyList<DpiStage>> ReadDpiStagesAsync(int stageCount, CancellationToken cancellationToken)
    {
        List<DpiStage> stages = [];
        for (int stage = 0; stage < stageCount; stage++)
        {
            byte[] record = await ReadAsync(Report8Protocol.DpiStageRead(stage), cancellationToken).ConfigureAwait(false);
            stages.Add(Report8Protocol.DecodeDpiStage(record, _model.DpiFormat)
                ?? throw new InvalidDataException($"Report-8 DPI stage {stage + 1} record {Convert.ToHexString(record)} is invalid."));
        }

        return stages;
    }

    // Optional like OpenMouse's reads: a setting without a valid value and check byte is left out.
    private async Task<IReadOnlyList<SettingStatus>> ReadSettingsAsync(CancellationToken cancellationToken)
    {
        List<SettingStatus> settings = [];
        byte[]? liftOff = await TryReadAsync(Report8Protocol.BuildFlashRead(Report8Protocol.LiftOff), cancellationToken).ConfigureAwait(false);
        if (liftOff is not null && Report8Protocol.CheckedByte(liftOff, 0) is { } liftOffCode && Report8Protocol.DecodeLiftOff(liftOffCode) is { } tenths)
        {
            settings.Add(new SettingStatus(DeviceFeature.LiftOffDistance, tenths, Report8Protocol.LiftOffChoices));
        }

        byte[]? block = await TryReadAsync(Report8Protocol.BuildFlashRead(Report8Protocol.DebounceAndMotionSync), cancellationToken).ConfigureAwait(false);
        if (block is not null && Report8Protocol.CheckedByte(block, 0) is { } milliseconds && Report8Protocol.DebounceChoices.Contains(milliseconds))
        {
            settings.Add(new SettingStatus(DeviceFeature.Debounce, milliseconds, Report8Protocol.DebounceChoices));
        }

        if (block is not null && Report8Protocol.CheckedByte(block, 2) is { } motionSync && Report8Protocol.OffOn.Contains(motionSync))
        {
            settings.Add(new SettingStatus(DeviceFeature.MotionSync, motionSync, Report8Protocol.OffOn));
        }

        return settings;
    }

    private async Task<byte[]> ReadAsync(FlashRead read, CancellationToken cancellationToken) =>
        await TryReadAsync(Report8Protocol.BuildFlashRead(read), cancellationToken).ConfigureAwait(false)
            ?? throw new DeviceNotRespondingException($"The mouse did not answer the flash read at 0x{read.Address:X4}: it may be asleep or out of range.");

    /// <summary>The data of the reply; null when none came in time or the mouse refused the command.</summary>
    private async Task<byte[]?> TryReadAsync(byte[] request, CancellationToken cancellationToken)
    {
        byte[]? reply = await _transport.ExchangeAsync(request, report => Report8Protocol.IsReplyTo(report, request), ReplyTimeout, cancellationToken)
            .ConfigureAwait(false);
        return reply is null ? null : Report8Protocol.ParseReply(reply);
    }
}
