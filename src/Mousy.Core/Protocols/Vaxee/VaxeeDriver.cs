namespace Mousy.Core.Protocols.Vaxee;

/// <summary>
/// VAXEE mice and receivers over feature report 0x0E on usage page FF05. Read-only: no write is validated on real
/// hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class VaxeeDriver : IMouseDriver
{
    // The vendor panel waits 100 ms before reading; a receiver may still answer an earlier request (hid.ts lines 10-12).
    private const int Attempts = 3;
    private static readonly TimeSpan ReplyDelay = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(150);

    private readonly GuardedTransport _transport;
    private readonly ushort _productId;
    private readonly bool _isReceiver;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    /// <summary>isReceiver: the USB device is a receiver; a mouse on its cable has no battery or paired mouse to read.</summary>
    public VaxeeDriver(IHidTransport transport, ushort productId, bool isReceiver, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _transport = new GuardedTransport(transport, new VaxeeCommandPolicy(), writesEnabled: false);
        _productId = productId;
        _isReceiver = isReceiver;
        _delay = delay;
    }

    /// <summary>The configuration collection: usage page FF05, usage 01, room for report 0x0E.</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == VaxeeProtocol.UsagePage
            && collection.Usage == VaxeeProtocol.Usage
            && collection.FeatureReportLength >= VaxeeProtocol.ReportLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse is awake.
        if (await TryReadAsync(VaxeeProtocol.ReadActiveDpiStage, [], cancellationToken).ConfigureAwait(false) is not { } stageData)
        {
            return null;
        }

        int activeStage = VaxeeProtocol.DecodeActiveDpiStage(stageData);
        List<DpiStage> stages = [];
        for (byte stage = 1; stage <= VaxeeProtocol.DpiStageCount; stage++)
        {
            int dpi = VaxeeProtocol.DecodeDpi(await ReadAsync(VaxeeProtocol.ReadDpiValue, [stage], cancellationToken).ConfigureAwait(false));
            stages.Add(new DpiStage(dpi, dpi));
        }

        int pollingRate = VaxeeProtocol.DecodePollingRate(await ReadAsync(VaxeeProtocol.ReadPollingRate, [], cancellationToken).ConfigureAwait(false));
        BatteryStatus battery = await ReadBatteryAsync(cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = await ReadSettingsAsync(cancellationToken).ConfigureAwait(false);
        byte[]? firmware = await TryReadAsync(VaxeeProtocol.ReadFirmware, [], cancellationToken).ConfigureAwait(false);
        return new MouseStatus(
            firmware is null ? null : VaxeeProtocol.DecodeFirmware(firmware), battery, stages, activeStage, pollingRate, VaxeeProtocol.LimitsOf(_productId), settings);
    }

    public async Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken)
    {
        if (!_isReceiver)
        {
            return null;
        }

        byte[]? mouse = await TryReadAsync(VaxeeProtocol.ReadMouseProductId, [], cancellationToken).ConfigureAwait(false);
        return new ReceiverStatus(null, mouse is null ? null : VaxeeProtocol.DecodeProductId(mouse), []);
    }

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => ReadOnly();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => ReadOnly();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => ReadOnly();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => ReadOnly();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => ReadOnly();

    public void Dispose()
    {
        _transport.Dispose();
        _oneCommandAtATime.Dispose();
    }

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: VAXEE has not been validated on real hardware."));

    // The vendor reads battery and charging in wireless mode only (api.js commands 0x0B and 0x10).
    private async Task<BatteryStatus> ReadBatteryAsync(CancellationToken cancellationToken)
    {
        if (!_isReceiver || await TryReadAsync(VaxeeProtocol.ReadBattery, [], cancellationToken).ConfigureAwait(false) is not { } steps)
        {
            return new BatteryStatus(null, false);
        }

        byte[]? charging = await TryReadAsync(VaxeeProtocol.ReadCharging, [], cancellationToken).ConfigureAwait(false);
        return VaxeeProtocol.DecodeBattery(steps, charging);
    }

    // Optional like OpenMouse's reads (hid.ts lines 101-107): a setting without a valid answer is left out.
    private async Task<IReadOnlyList<SettingStatus>> ReadSettingsAsync(CancellationToken cancellationToken)
    {
        List<SettingStatus> settings = [];
        byte[]? debounce = await TryReadAsync(VaxeeProtocol.ReadDebounce, [], cancellationToken).ConfigureAwait(false);
        if (debounce is not null && VaxeeProtocol.DecodeDebounce(debounce) is { } milliseconds)
        {
            settings.Add(new SettingStatus(DeviceFeature.Debounce, milliseconds, VaxeeProtocol.DebounceChoices));
        }

        VaxeeRead tracking = VaxeeProtocol.TrackingReadOf(_productId);
        byte[]? trackingData = await TryReadAsync(tracking, [], cancellationToken).ConfigureAwait(false);
        if (trackingData is not null && VaxeeProtocol.DecodeMotionSync(trackingData, tracking) is { } motionSync)
        {
            settings.Add(new SettingStatus(DeviceFeature.MotionSync, motionSync, VaxeeProtocol.OffOn));
        }

        return settings;
    }

    private async Task<byte[]> ReadAsync(VaxeeRead read, byte[] args, CancellationToken cancellationToken) =>
        await TryReadAsync(read, args, cancellationToken).ConfigureAwait(false)
            ?? throw new DeviceNotRespondingException($"VAXEE did not answer command 0x{read.Code:X2}: the mouse may be asleep or out of range.");

    /// <summary>The data of the first valid reply; null when the device never gave one.</summary>
    private async Task<byte[]?> TryReadAsync(VaxeeRead read, byte[] args, CancellationToken cancellationToken)
    {
        byte[] request = VaxeeProtocol.BuildRequest(read, args);
        await _oneCommandAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                if (attempt > 0)
                {
                    await _delay(RetryDelay, cancellationToken).ConfigureAwait(false);
                }

                await _transport.SetFeatureAsync(request, cancellationToken).ConfigureAwait(false);
                await _delay(ReplyDelay, cancellationToken).ConfigureAwait(false);
                byte[] response = await _transport.GetFeatureAsync(VaxeeProtocol.ReportId, cancellationToken).ConfigureAwait(false);
                if (VaxeeProtocol.ParseReply(response, read, args) is { } data)
                {
                    return data;
                }
            }
        }
        finally
        {
            _ = _oneCommandAtATime.Release();
        }

        return null;
    }
}
