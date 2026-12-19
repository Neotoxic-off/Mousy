namespace Mousy.Core.Protocols.Ninjutso;

/// <summary>
/// Ninjutso Sora V2 over feature reports 5 and 4 on a vendor-defined collection. Read-only: no write is validated on real
/// hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class NinjutsoDriver : IMouseDriver
{
    private const int Attempts = 3;

    // NinjaForce waits 15 ms after a command, 90 ms after the settings request, 5 ms after the paired-id request.
    private static readonly TimeSpan CommandReplyDelay = TimeSpan.FromMilliseconds(15);
    private static readonly TimeSpan SettingsReplyDelay = TimeSpan.FromMilliseconds(90);
    private static readonly TimeSpan PairedIdReplyDelay = TimeSpan.FromMilliseconds(5);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(60);

    private readonly GuardedTransport _transport;
    private readonly bool _isReceiver;
    private readonly bool _isFastReceiver;
    private readonly int _settingsLength;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    /// <summary>
    /// isFastReceiver: an 8K receiver, the only link that reports a polling code. settingsLength: the collection's feature
    /// length, 74 on the compact firmware, 704 otherwise.
    /// </summary>
    public NinjutsoDriver(IHidTransport transport, bool isReceiver, bool isFastReceiver, int settingsLength, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _transport = new GuardedTransport(transport, new NinjutsoCommandPolicy(), writesEnabled: false);
        _isReceiver = isReceiver;
        _isFastReceiver = isFastReceiver;
        _settingsLength = settingsLength >= NinjutsoProtocol.FullSettingsLength ? NinjutsoProtocol.FullSettingsLength : NinjutsoProtocol.CompactSettingsLength;
        _delay = delay;
    }

    /// <summary>A vendor-defined collection with room for the compact settings report.</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.IsVendorDefined && collection.FeatureReportLength >= NinjutsoProtocol.CompactSettingsLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The profile read tells whether the mouse is awake; the settings block is per profile.
        byte[]? profileReply = await TryReadAsync(
            NinjutsoProtocol.BuildProfileRequest(), CommandReplyDelay, reply => NinjutsoProtocol.DecodeProfile(reply) is not null, cancellationToken).ConfigureAwait(false);
        if (profileReply is null || NinjutsoProtocol.DecodeProfile(profileReply) is not { } profile)
        {
            return null;
        }

        byte[]? settings = await TryReadAsync(
            NinjutsoProtocol.BuildSettingsRequest(profile, _settingsLength), SettingsReplyDelay,
            reply => NinjutsoProtocol.IsValidSettings(reply, _settingsLength), cancellationToken).ConfigureAwait(false);
        if (settings is null)
        {
            return null;
        }

        string? firmware = await ReadFirmwareAsync(_isReceiver ? NinjutsoProtocol.RelayedMouse : NinjutsoProtocol.LocalDevice, cancellationToken).ConfigureAwait(false);
        return new MouseStatus(
            firmware,
            NinjutsoProtocol.DecodeBattery(settings, _isReceiver),
            NinjutsoProtocol.DecodeStages(settings),
            NinjutsoProtocol.DecodeActiveStage(settings),
            NinjutsoProtocol.DecodePollingRate(settings, _isFastReceiver),
            NinjutsoProtocol.LimitsOf(_isFastReceiver),
            [NinjutsoProtocol.DecodeMotionSync(settings)]);
    }

    public async Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken)
    {
        if (!_isReceiver)
        {
            return null;
        }

        string? firmware = await ReadFirmwareAsync(NinjutsoProtocol.LocalDevice, cancellationToken).ConfigureAwait(false);
        byte[]? paired = await TryReadAsync(
            NinjutsoProtocol.BuildPairedProductIdRequest(), PairedIdReplyDelay,
            reply => NinjutsoProtocol.DecodePairedProductId(reply) is not null, cancellationToken).ConfigureAwait(false);
        return new ReceiverStatus(firmware, paired is null ? null : NinjutsoProtocol.DecodePairedProductId(paired), []);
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
        Task.FromException(new CommandRejectedException("Writes are disabled: the Ninjutso Sora V2 has not been validated on real hardware."));

    private async Task<string?> ReadFirmwareAsync(byte selector, CancellationToken cancellationToken)
    {
        byte[]? reply = await TryReadAsync(
            NinjutsoProtocol.BuildFirmwareRequest(selector), CommandReplyDelay,
            candidate => NinjutsoProtocol.DecodeFirmware(candidate) is not null, cancellationToken).ConfigureAwait(false);
        return reply is null ? null : NinjutsoProtocol.DecodeFirmware(reply);
    }

    /// <summary>The first reply isValid accepts, read back on the request's report; null when the device never gave one.</summary>
    private async Task<byte[]?> TryReadAsync(byte[] request, TimeSpan replyDelay, Func<byte[], bool> isValid, CancellationToken cancellationToken)
    {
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
                await _delay(replyDelay, cancellationToken).ConfigureAwait(false);
                byte[] reply = await _transport.GetFeatureAsync(request[0], cancellationToken).ConfigureAwait(false);
                if (isValid(reply))
                {
                    return reply;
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
