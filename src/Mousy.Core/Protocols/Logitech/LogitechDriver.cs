namespace Mousy.Core.Protocols.Logitech;

// Probe and read order ported from OpenMouse mouse-protocol (AGPL-3.0, commit 69cc6b9d), src/drivers/logitech/hidpp.ts.
// Sources and timeouts: docs/protocols/logitech-hidpp.md sections 3 and 4.

/// <summary>
/// Logitech G mice on HID++ 2.0, on their cable (device index 0xFF) or behind a Lightspeed receiver (slots 1-6).
/// Read-only until validated on a real Logitech mouse: every Set method refuses without sending anything.
/// </summary>
public sealed class LogitechDriver : IMouseDriver
{
    private const string ReadOnlyReason = "Logitech mice are read-only until validated on real hardware.";
    private const int BusyRetries = 3;
    private const int MaxFirmwareEntities = 8;
    private const byte FirstSensor = 0;
    private const byte XDirection = 0;
    private const byte FirstPage = 0;
    private const byte CableConnection = 0;
    private const byte LightspeedConnection = 1;

    // Spec 3.2: a short probe keeps empty slots cheap; a mouse that answered gets the radio timeout.
    private static readonly TimeSpan ProbeTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(2);

    private static readonly byte[] ReceiverSlots = [0x01, 0x02, 0x03, 0x04, 0x05, 0x06];

    // Spec 3.2 step 5: a cable link can answer on 0xFF without a sensor while the mouse sits on 0x01.
    private static readonly byte[] CableIndexes = [LogitechProtocol.WiredDeviceIndex, 0x01];

    // A slot with one of these is a mouse (a keyboard answers too); the extended feature is preferred.
    private static readonly ushort[] SensorFeatures = [HidppFeature.ExtendedDpi, HidppFeature.AdjustableDpi];

    private static readonly ushort[] OtherFeatures =
    [
        HidppFeature.DeviceInfo, HidppFeature.UnifiedBattery, HidppFeature.BatteryLevel, HidppFeature.BatteryVoltage,
        HidppFeature.ExtendedReportRate, HidppFeature.ReportRate, HidppFeature.OnboardProfiles,
    ];

    private readonly LogitechCommandPolicy _policy = new();
    private readonly GuardedReportTransport _transport;
    private readonly bool _longReportsOnly;
    private readonly bool _isReceiver;
    private readonly SemaphoreSlim _oneReadAtATime = new(1, 1);

    /// <summary>
    /// longReportsOnly: the interface has no short-report collection, so every request goes out as a long report.
    /// isReceiver: a Lightspeed receiver, whose mouse sits on a pairing slot.
    /// </summary>
    public LogitechDriver(IHidReportTransport transport, bool longReportsOnly, bool isReceiver)
    {
        _transport = new GuardedReportTransport(transport, _policy);
        _longReportsOnly = longReportsOnly;
        _isReceiver = isReceiver;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        await _oneReadAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            HidppMouse? mouse = await FindMouseAsync(cancellationToken).ConfigureAwait(false);
            return mouse is null ? null : await ReadMouseAsync(mouse, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _ = _oneReadAtATime.Release();
        }
    }

    // shortcut: receiver registers (firmware, pairing table) are not read yet; add them from spec 3.4 when a receiver is at hand.
    public Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken) =>
        Task.FromResult(_isReceiver ? new ReceiverStatus(null, null, []) : null);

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

    private static Task Refuse() => Task.FromException(new NotSupportedException(ReadOnlyReason));

    private async Task<HidppMouse?> FindMouseAsync(CancellationToken cancellationToken)
    {
        foreach (byte device in _isReceiver ? ReceiverSlots : CableIndexes)
        {
            KeyValuePair<ushort, byte>? sensor = await ProbeSensorAsync(device, cancellationToken).ConfigureAwait(false);
            if (sensor is { } found)
            {
                return await DiscoverAsync(device, found, cancellationToken).ConfigureAwait(false);
            }
        }

        return null;
    }

    // The sensor feature and its index; null when nothing answers HID++ 2.0 on this index or it has no sensor.
    private async Task<KeyValuePair<ushort, byte>?> ProbeSensorAsync(byte device, CancellationToken cancellationToken)
    {
        foreach (ushort sensor in SensorFeatures)
        {
            HidppReply? reply = await ExchangeAsync(LookUp(device, sensor), ProbeTimeout, cancellationToken).ConfigureAwait(false);

            // Silence or a HID++ 1.0 error: an empty slot, or its mouse sleeps (spec 3.3).
            if (reply is null || reply.Kind == HidppReplyKind.Hidpp10Error)
            {
                return null;
            }

            if (Learn(device, sensor, reply) is { } index)
            {
                return new KeyValuePair<ushort, byte>(sensor, index);
            }
        }

        return null;
    }

    private async Task<HidppMouse> DiscoverAsync(byte device, KeyValuePair<ushort, byte> sensor, CancellationToken cancellationToken)
    {
        Dictionary<ushort, byte> features = new() { [sensor.Key] = sensor.Value };
        foreach (ushort feature in OtherFeatures)
        {
            HidppReply reply = await RequestAsync(LookUp(device, feature), cancellationToken).ConfigureAwait(false);
            if (Learn(device, feature, reply) is { } index)
            {
                features[feature] = index;
            }
        }

        return new HidppMouse(device, features);
    }

    private async Task<MouseStatus> ReadMouseAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        string? firmware = await ReadFirmwareAsync(mouse, cancellationToken).ConfigureAwait(false);
        BatteryStatus battery = await ReadBatteryAsync(mouse, cancellationToken).ConfigureAwait(false);
        (DpiStage dpi, DpiRange range) = await ReadDpiAsync(mouse, cancellationToken).ConfigureAwait(false);
        (int pollingRate, IReadOnlyList<int> pollingRates) = await ReadReportRateAsync(mouse, cancellationToken).ConfigureAwait(false);
        MouseLimits limits = new(range.Min, range.Max, range.Step, pollingRates);

        // The host DPI is one value; onboard DPI stages live in profile memory, which is not read.
        return new MouseStatus(firmware, battery, [dpi], 0, pollingRate, limits, [])
        {
            Profiles = await ReadProfilesAsync(mouse, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<string?> ReadFirmwareAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        byte[]? info = await ReadAsync(mouse, LogitechProtocol.GetDeviceInfo, [], cancellationToken).ConfigureAwait(false);
        int entities = info is null ? 0 : Math.Min((int)info[0], MaxFirmwareEntities);
        for (byte entity = 0; entity < entities; entity++)
        {
            byte[]? entityInfo = await ReadAsync(mouse, LogitechProtocol.GetFirmwareInfo, [entity], cancellationToken).ConfigureAwait(false);
            if (entityInfo is not null && LogitechProtocol.DecodeFirmware(entityInfo) is { } firmware)
            {
                return firmware;
            }
        }

        return null;
    }

    // Spec 4.5 order of preference; a wired mouse without a battery reports an unknown level.
    private async Task<BatteryStatus> ReadBatteryAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        if (await ReadAsync(mouse, LogitechProtocol.GetUnifiedBattery, [], cancellationToken).ConfigureAwait(false) is { } unified)
        {
            return LogitechProtocol.DecodeUnifiedBattery(unified);
        }

        if (await ReadAsync(mouse, LogitechProtocol.GetBatteryLevel, [], cancellationToken).ConfigureAwait(false) is { } level)
        {
            return LogitechProtocol.DecodeBatteryLevel(level);
        }

        byte[]? voltage = await ReadAsync(mouse, LogitechProtocol.GetBatteryVoltage, [], cancellationToken).ConfigureAwait(false);
        return voltage is null ? new BatteryStatus(null, IsCharging: false) : LogitechProtocol.DecodeBatteryVoltage(voltage);
    }

    private async Task<(DpiStage Dpi, DpiRange Range)> ReadDpiAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        if (await ReadAsync(mouse, LogitechProtocol.GetExtendedDpi, [FirstSensor], cancellationToken).ConfigureAwait(false) is { } extended)
        {
            DpiStage dpi = LogitechProtocol.DecodeExtendedDpi(extended);

            // shortcut: reads the first page of ranges only (6 values); read pages 1.. if a sensor lists more.
            byte[]? ranges = await ReadAsync(mouse, LogitechProtocol.GetExtendedDpiRanges, [FirstSensor, XDirection, FirstPage], cancellationToken).ConfigureAwait(false);
            return (dpi, (ranges is null ? null : LogitechProtocol.DecodeExtendedDpiRanges(ranges)) ?? new DpiRange(dpi.X, dpi.X, 1));
        }

        byte[] legacy = await ReadAsync(mouse, LogitechProtocol.GetSensorDpi, [FirstSensor], cancellationToken).ConfigureAwait(false)
            ?? throw new InvalidDataException("The Logitech mouse answered the probe but refused its DPI read.");
        DpiStage sensorDpi = LogitechProtocol.DecodeSensorDpi(legacy);
        byte[]? list = await ReadAsync(mouse, LogitechProtocol.GetSensorDpiList, [FirstSensor], cancellationToken).ConfigureAwait(false);
        return (sensorDpi, (list is null ? null : LogitechProtocol.DecodeSensorDpiList(list)) ?? new DpiRange(sensorDpi.X, sensorDpi.X, 1));
    }

    // Spec 4.7: 0x8061 takes the link (0 cable, 1 Lightspeed); without it a Superlight 2 lists its cable rates.
    private async Task<(int Hertz, IReadOnlyList<int> Choices)> ReadReportRateAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        byte connection = _isReceiver ? LightspeedConnection : CableConnection;
        if (await ReadAsync(mouse, LogitechProtocol.GetExtendedReportRate, [connection], cancellationToken).ConfigureAwait(false) is { } code)
        {
            byte[]? mask = await ReadAsync(mouse, LogitechProtocol.GetExtendedReportRateList, [connection], cancellationToken).ConfigureAwait(false);
            return (LogitechProtocol.DecodeExtendedReportRate(code), mask is null ? [] : LogitechProtocol.DecodeExtendedReportRates(mask));
        }

        if (await ReadAsync(mouse, LogitechProtocol.GetReportRate, [], cancellationToken).ConfigureAwait(false) is { } interval)
        {
            byte[]? bitmap = await ReadAsync(mouse, LogitechProtocol.GetReportRateList, [], cancellationToken).ConfigureAwait(false);
            return (LogitechProtocol.DecodeReportRate(interval), bitmap is null ? [] : LogitechProtocol.DecodeReportRates(bitmap));
        }

        return (0, []);
    }

    // Spec 4.8: the current profile means something only in onboard mode.
    private async Task<ProfileStatus?> ReadProfilesAsync(HidppMouse mouse, CancellationToken cancellationToken)
    {
        byte[]? mode = await ReadAsync(mouse, LogitechProtocol.GetOnboardMode, [], cancellationToken).ConfigureAwait(false);
        if (mode is null || !LogitechProtocol.IsOnboardMode(mode))
        {
            return null;
        }

        byte[]? info = await ReadAsync(mouse, LogitechProtocol.GetOnboardInfo, [], cancellationToken).ConfigureAwait(false);
        byte[]? current = await ReadAsync(mouse, LogitechProtocol.GetCurrentProfile, [], cancellationToken).ConfigureAwait(false);
        return info is null || current is null ? null : LogitechProtocol.DecodeProfiles(info, current);
    }

    // The reply parameters; null when the mouse lacks the feature or refuses the read.
    private async Task<byte[]?> ReadAsync(HidppMouse mouse, HidppRead read, byte[] parameters, CancellationToken cancellationToken)
    {
        if (!mouse.Features.TryGetValue(read.Feature, out byte index))
        {
            return null;
        }

        HidppReply reply = await RequestAsync(new HidppRequest(mouse.Device, index, read.Function, parameters), cancellationToken).ConfigureAwait(false);
        return reply.Kind == HidppReplyKind.Success ? reply.Parameters : null;
    }

    // The mouse answered the probe, so silence now means it fell asleep in the middle of the read.
    private async Task<HidppReply> RequestAsync(HidppRequest request, CancellationToken cancellationToken) =>
        await ExchangeAsync(request, ReadTimeout, cancellationToken).ConfigureAwait(false)
            ?? throw new DeviceNotRespondingException($"Logitech device {request.Device:X2} stopped answering during the read.");

    // Null when the device did not answer in time. Spec 2.5: a busy device gets the request again, up to 3 times.
    private async Task<HidppReply?> ExchangeAsync(HidppRequest request, TimeSpan timeout, CancellationToken cancellationToken)
    {
        byte[] report = LogitechProtocol.BuildRequest(request, _longReportsOnly);
        for (int attempt = 0; ; attempt++)
        {
            byte[]? answer = await _transport.ExchangeAsync(report, candidate => LogitechProtocol.IsReply(report, candidate), timeout, cancellationToken).ConfigureAwait(false);
            if (answer is null)
            {
                return null;
            }

            HidppReply reply = LogitechProtocol.ParseReply(answer);
            if (!reply.IsBusy || attempt == BusyRetries)
            {
                return reply;
            }
        }
    }

    private static HidppRequest LookUp(byte device, ushort feature) =>
        new(device, LogitechProtocol.RootIndex, LogitechProtocol.GetFeature.Function, [(byte)(feature >> 8), (byte)feature]);

    private byte? Learn(byte device, ushort feature, HidppReply reply)
    {
        byte? index = reply.Kind == HidppReplyKind.Success ? LogitechProtocol.DecodeFeatureIndex(reply.Parameters) : null;
        if (index is { } found)
        {
            _policy.Learn(device, found, feature);
        }

        return index;
    }

    /// <summary>The device index the mouse answered on, and the index of each feature it has.</summary>
    private sealed record HidppMouse(byte Device, IReadOnlyDictionary<ushort, byte> Features);
}
