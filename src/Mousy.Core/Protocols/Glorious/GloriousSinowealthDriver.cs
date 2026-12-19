namespace Mousy.Core.Protocols.Glorious;

/// <summary>
/// Glorious SinoWealth mice over feature reports 5 (commands, short answers) and 4 (settings block) on usage page FF00.
/// Windows enumerates the two reports as two collections, so the driver holds one transport per report. Read-only: no
/// write is validated on real hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class GloriousSinowealthDriver : IMouseDriver
{
    // libratbag and OpenRGB wait for the mouse to answer before reading (sinowealth-hid.ts lines 45-47).
    private const int Attempts = 3;
    private static readonly TimeSpan ReplyDelay = TimeSpan.FromMilliseconds(60);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(150);

    private readonly GuardedTransport _commands;
    private readonly GuardedTransport _config;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    public GloriousSinowealthDriver(IHidTransport commands, IHidTransport config, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _commands = new GuardedTransport(commands, new GloriousSinowealthCommandPolicy(), writesEnabled: false);
        _config = new GuardedTransport(config, new GloriousSinowealthCommandPolicy(), writesEnabled: false);
        _delay = delay;
    }

    /// <summary>The command collection: usage page FF00 holding only the 6-byte report 5 (OpenRGB "cmd_device").</summary>
    public static bool IsCommandInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == GloriousSinowealthProtocol.UsagePage
            && collection.FeatureReportLength == GloriousSinowealthProtocol.CommandLength;
    }

    /// <summary>The settings collection: usage page FF00 with room for a settings block (520 bytes on the Model O).</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == GloriousSinowealthProtocol.UsagePage
            && collection.FeatureReportLength >= GloriousSinowealthProtocol.MinConfigLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        if (await TryReadAsync(GloriousSinowealthProtocol.GetConfig, _config, GloriousSinowealthProtocol.ConfigReportId, GloriousSinowealthProtocol.IsValidConfig, cancellationToken)
            .ConfigureAwait(false) is not { } config)
        {
            return null;
        }

        IReadOnlyList<DpiStage> stages = GloriousSinowealthProtocol.DecodeStages(config);
        byte[]? firmware = await TryReadAsync(
            GloriousSinowealthProtocol.ReadFirmware, _commands, GloriousSinowealthProtocol.CommandReportId,
            reply => GloriousSinowealthProtocol.DecodeFirmware(reply) is not null, cancellationToken).ConfigureAwait(false);
        byte[]? debounce = await TryReadAsync(
            GloriousSinowealthProtocol.ReadDebounce, _commands, GloriousSinowealthProtocol.CommandReportId,
            reply => GloriousSinowealthProtocol.DecodeDebounce(reply) is not null, cancellationToken).ConfigureAwait(false);
        IReadOnlyList<SettingStatus> settings = debounce is not null && GloriousSinowealthProtocol.DecodeDebounce(debounce) is { } milliseconds
            ? [new SettingStatus(DeviceFeature.Debounce, milliseconds, GloriousSinowealthProtocol.DebounceChoices)]
            : [];
        return new MouseStatus(
            firmware is null ? null : GloriousSinowealthProtocol.DecodeFirmware(firmware),
            new BatteryStatus(null, false),
            stages,
            GloriousSinowealthProtocol.DecodeActiveStage(config, stages.Count),
            GloriousSinowealthProtocol.DecodePollingRate(config),
            GloriousSinowealthProtocol.LimitsOf(config),
            settings);
    }

    // Wired only: no receiver.
    public Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken) => Task.FromResult<ReceiverStatus?>(null);

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => ReadOnly();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => ReadOnly();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => ReadOnly();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => ReadOnly();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => ReadOnly();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => ReadOnly();

    public void Dispose()
    {
        _commands.Dispose();
        _config.Dispose();
        _oneCommandAtATime.Dispose();
    }

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: this Glorious mouse has not been validated on real hardware."));

    /// <summary>Sends the command on report 5, then returns the first reply isValid accepts; null when none came.</summary>
    private async Task<byte[]?> TryReadAsync(
        byte command, GuardedTransport replyTransport, byte replyReportId, Func<byte[], bool> isValid, CancellationToken cancellationToken)
    {
        byte[] request = GloriousSinowealthProtocol.BuildCommand(command);
        await _oneCommandAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                if (attempt > 0)
                {
                    await _delay(RetryDelay, cancellationToken).ConfigureAwait(false);
                }

                await _commands.SetFeatureAsync(request, cancellationToken).ConfigureAwait(false);
                await _delay(ReplyDelay, cancellationToken).ConfigureAwait(false);
                byte[] reply = await replyTransport.GetFeatureAsync(replyReportId, cancellationToken).ConfigureAwait(false);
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
