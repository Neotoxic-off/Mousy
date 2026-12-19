namespace Mousy.Core.Protocols.EndgameGear;

/// <summary>
/// Endgame Gear OP1 8K v2 over feature reports 0xA1 / 0xA0 on usage page FF01. Read-only: no write is validated on real
/// hardware, so every setter fails and the command policy forbids every write.
/// </summary>
public sealed class EndgameOp1Driver : IMouseDriver
{
    // The device holds its last reply and answers 0x03 while busy: resend, wait, read again (re/PROTOCOL.md section 2).
    private const int Attempts = 3;
    private static readonly TimeSpan ConfigReplyDelay = TimeSpan.FromMilliseconds(80);
    private static readonly TimeSpan FirmwareReplyDelay = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(200);

    private readonly GuardedTransport _transport;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    public EndgameOp1Driver(IHidTransport transport, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _transport = new GuardedTransport(transport, new EndgameOp1CommandPolicy(), writesEnabled: false);
        _delay = delay;
    }

    /// <summary>The configuration collection: usage page FF01, usage 02, room for the 1041-byte config report.</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == EndgameOp1Protocol.UsagePage
            && collection.Usage == EndgameOp1Protocol.Usage
            && collection.FeatureReportLength >= EndgameOp1Protocol.ConfigLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        byte[]? config = await TryReadAsync(
            EndgameOp1Protocol.LoadConfig, EndgameOp1Protocol.ConfigReportId, ConfigReplyDelay, EndgameOp1Protocol.IsValidConfig, cancellationToken).ConfigureAwait(false);
        if (config is null || EndgameOp1Protocol.DecodePollingRate(config) is not { } pollingRate)
        {
            return null;
        }

        byte[]? firmware = await TryReadAsync(
            EndgameOp1Protocol.ReadFirmware, EndgameOp1Protocol.CommandReportId, FirmwareReplyDelay,
            reply => EndgameOp1Protocol.DecodeFirmware(reply) is not null, cancellationToken).ConfigureAwait(false);

        // The wired firmware does not keep the stage in use (egg-op1-hid.ts readStatus): stage 1 stands for it.
        return new MouseStatus(
            firmware is null ? null : EndgameOp1Protocol.DecodeFirmware(firmware),
            new BatteryStatus(null, false),
            EndgameOp1Protocol.DecodeStages(config),
            0,
            pollingRate,
            EndgameOp1Protocol.Limits,
            EndgameOp1Protocol.DecodeSettings(config));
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
        _transport.Dispose();
        _oneCommandAtATime.Dispose();
    }

    private static Task ReadOnly() =>
        Task.FromException(new CommandRejectedException("Writes are disabled: the Endgame Gear OP1 8K v2 has not been validated on real hardware."));

    /// <summary>The first reply isValid accepts; null when the device never gave one.</summary>
    private async Task<byte[]?> TryReadAsync(
        byte operation, byte replyReportId, TimeSpan replyDelay, Func<byte[], bool> isValid, CancellationToken cancellationToken)
    {
        byte[] command = EndgameOp1Protocol.BuildCommand(operation);
        await _oneCommandAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            for (int attempt = 0; attempt < Attempts; attempt++)
            {
                if (attempt > 0)
                {
                    await _delay(RetryDelay, cancellationToken).ConfigureAwait(false);
                }

                await _transport.SetFeatureAsync(command, cancellationToken).ConfigureAwait(false);
                await _delay(replyDelay, cancellationToken).ConfigureAwait(false);
                byte[] reply = await _transport.GetFeatureAsync(replyReportId, cancellationToken).ConfigureAwait(false);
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
