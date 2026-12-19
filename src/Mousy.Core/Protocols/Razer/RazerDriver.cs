namespace Mousy.Core.Protocols.Razer;

// Ported from OpenMouse mouse-protocol (AGPL-3.0-or-later, Copyright (C) 2026 OpenMouse-Project),
// src/drivers/razer/hid.ts (readStatus, readPollingRateHz, the exchange loop). See docs/protocols/razer.md section 5.

/// <summary>
/// Read-only Razer driver: firmware, battery, DPI stages and polling rate. Every Set method refuses without sending
/// anything, until a Razer is validated on real hardware (.chef.md, Razer exception).
/// </summary>
internal sealed class RazerDriver : IMouseDriver
{
    private const int Attempts = 3;
    private const int MinDpi = 100;

    // The vendor software steps DPI by 50 (OpenMouse hid.ts:102-105).
    private const int DpiStep = 50;

    // OpenMouse reads stages with NOSTORE and verified it on hardware (codec.ts:105).
    private const byte StagesStore = 0x00;
    private const byte ExtendedPollingArg = 0x00;

    // OpenMouse waits 100 ms between reads of a busy mouse (hid.ts:106).
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(100);

    private readonly ReadOnlyFeatureExchange _exchange;
    private readonly RazerModel _model;
    private readonly Func<TimeSpan, CancellationToken, Task> _delay;

    public RazerDriver(IFeatureExchange exchange, RazerModel model, Func<TimeSpan, CancellationToken, Task> delay)
    {
        _exchange = new ReadOnlyFeatureExchange(exchange, new RazerCommandPolicy());
        _model = model;
        _delay = delay;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // No firmware answer: asleep, out of range, or Synapse holds the collection.
        RazerReply? firmware = await ExchangeAsync(RazerProtocol.ReadFirmware, _model.TransactionId, [], cancellationToken).ConfigureAwait(false);
        if (firmware?.Status != RazerReplyStatus.Ok)
        {
            return null;
        }

        BatteryStatus battery = await ReadBatteryAsync(cancellationToken).ConfigureAwait(false);
        RazerDpiStages dpi = await ReadDpiAsync(cancellationToken).ConfigureAwait(false);
        int pollingRate = await ReadPollingRateAsync(cancellationToken).ConfigureAwait(false);
        MouseLimits limits = new(MinDpi, _model.MaxDpi, DpiStep, _model.PollingRatesHz);
        return new MouseStatus(RazerProtocol.DecodeFirmware(firmware.Args), battery, dpi.Stages, dpi.ActiveIndex, pollingRate, limits, []);
    }

    // A HyperSpeed receiver relays the mouse's frames; it has nothing of its own to read.
    public Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken) => Task.FromResult<ReceiverStatus?>(null);

    public Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetProfileNameAsync(string name, CancellationToken cancellationToken) => throw ReadOnly();

    public Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken) => throw ReadOnly();

    public void Dispose() => _exchange.Dispose();

    private static CommandRejectedException ReadOnly() =>
        new("Razer mice are read-only: writes wait for validation on a real Razer.");

    // Battery and charging are optional (spec 5.5): a mouse that does not answer shows an unknown level.
    private async Task<BatteryStatus> ReadBatteryAsync(CancellationToken cancellationToken)
    {
        if (_model.Battery == RazerBattery.None)
        {
            return new BatteryStatus(null, IsCharging: false);
        }

        byte[]? level = await ReadOptionalAsync(RazerProtocol.ReadBattery, _model.TransactionId, [], cancellationToken).ConfigureAwait(false);
        byte[]? charging = _model.Battery == RazerBattery.LevelAndCharging
            ? await ReadOptionalAsync(RazerProtocol.ReadCharging, _model.TransactionId, [], cancellationToken).ConfigureAwait(false)
            : null;
        return new BatteryStatus(level is null ? null : RazerProtocol.DecodeBatteryPercent(level), charging is not null && RazerProtocol.DecodeCharging(charging));
    }

    // The stage table when the mouse has one, else its current DPI as a single stage.
    private async Task<RazerDpiStages> ReadDpiAsync(CancellationToken cancellationToken)
    {
        byte[]? stages = await ReadOptionalAsync(RazerProtocol.ReadDpiStages, _model.DpiStagesTransactionId, [StagesStore], cancellationToken).ConfigureAwait(false);
        if (stages is not null)
        {
            return RazerProtocol.DecodeDpiStages(stages);
        }

        RazerReply? current = await ExchangeAsync(RazerProtocol.ReadDpi, _model.TransactionId, [_model.DpiStore], cancellationToken).ConfigureAwait(false);
        return new RazerDpiStages([RazerProtocol.DecodeDpi(Required(current, RazerProtocol.ReadDpi))], 0);
    }

    // Some models answer only one of the two polling commands, and it can depend on the link (spec 5.4): try both.
    private async Task<int> ReadPollingRateAsync(CancellationToken cancellationToken)
    {
        (RazerCommand Command, byte[] Args, Func<byte[], int> Decode) legacy = (RazerProtocol.ReadPollingRate, [], RazerProtocol.DecodePollingRate);
        (RazerCommand Command, byte[] Args, Func<byte[], int> Decode) extended =
            (RazerProtocol.ReadExtendedPollingRate, [ExtendedPollingArg], RazerProtocol.DecodeExtendedPollingRate);
        (RazerCommand Command, byte[] Args, Func<byte[], int> Decode) first = _model.PrefersExtendedPolling ? extended : legacy;
        (RazerCommand Command, byte[] Args, Func<byte[], int> Decode) second = _model.PrefersExtendedPolling ? legacy : extended;

        byte[]? preferred = await ReadOptionalAsync(first.Command, _model.TransactionId, first.Args, cancellationToken).ConfigureAwait(false);
        if (preferred is not null)
        {
            return first.Decode(preferred);
        }

        RazerReply? fallback = await ExchangeAsync(second.Command, _model.TransactionId, second.Args, cancellationToken).ConfigureAwait(false);
        return second.Decode(Required(fallback, second.Command));
    }

    private async Task<byte[]?> ReadOptionalAsync(RazerCommand command, byte transactionId, byte[] args, CancellationToken cancellationToken)
    {
        RazerReply? reply = await ExchangeAsync(command, transactionId, args, cancellationToken).ConfigureAwait(false);
        return reply?.Status == RazerReplyStatus.Ok ? reply.Args : null;
    }

    private static byte[] Required(RazerReply? reply, RazerCommand command) => reply switch
    {
        null => throw new DeviceNotRespondingException(
            $"Razer did not answer class 0x{command.Class:X2} command 0x{command.Id:X2}: the mouse may be asleep or out of range."),
        { Status: RazerReplyStatus.Unsupported } => throw new InvalidDataException(
            $"Razer answered 'not supported' to class 0x{command.Class:X2} command 0x{command.Id:X2}, which this model must support."),
        _ => reply.Args,
    };

    /// <summary>The first Ok or Unsupported reply; null when the mouse never gave one. Reads are safe to resend.</summary>
    private async Task<RazerReply?> ExchangeAsync(RazerCommand command, byte transactionId, byte[] args, CancellationToken cancellationToken)
    {
        byte[] request = RazerProtocol.BuildRequest(command, transactionId, args);
        for (int attempt = 0; attempt < Attempts; attempt++)
        {
            byte[]? response = await _exchange.ExchangeAsync(request, _model.ReplyWait, cancellationToken).ConfigureAwait(false);
            RazerReply? reply = response is null ? null : RazerProtocol.ParseReply(response, command);
            if (reply is not null)
            {
                return reply;
            }

            await _delay(RetryDelay, cancellationToken).ConfigureAwait(false);
        }

        return null;
    }
}
