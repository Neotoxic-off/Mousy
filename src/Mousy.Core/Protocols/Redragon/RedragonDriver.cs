namespace Mousy.Core.Protocols.Redragon;

/// <summary>
/// Redragon Holtek mice over feature report 2 on usage page FFA0. Read-only: no write is validated on real hardware, so
/// every setter fails and the command policy forbids every write, commit and session frame.
/// </summary>
public sealed class RedragonDriver : IMouseDriver
{
    private readonly GuardedTransport _transport;
    private readonly RedragonModel _model;
    private readonly SemaphoreSlim _oneCommandAtATime = new(1, 1);

    internal RedragonDriver(IHidTransport transport, RedragonModel model)
    {
        _transport = new GuardedTransport(transport, new RedragonCommandPolicy(), writesEnabled: false);
        _model = model;
    }

    /// <summary>The configuration collection: usage page FFA0, usage 01, room for report 2 (holtek.ts lines 1-5).</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.UsagePage == RedragonProtocol.UsagePage
            && collection.Usage == RedragonProtocol.Usage
            && collection.FeatureReportLength >= RedragonProtocol.ReportLength;
    }

    // The active profile's stages and polling, as OpenMouse reads them (drivers/redragon/hid.ts lines 458-485).
    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // The first read tells whether the mouse answers at all.
        if (await TryReadAsync(RedragonProtocol.ActiveProfileAddress, 1, cancellationToken).ConfigureAwait(false) is not { } profileData)
        {
            return null;
        }

        int profile = RedragonProtocol.DecodeProfile(profileData[0]);
        int activeStage = RedragonProtocol.DecodeActiveStage((await ReadAsync(RedragonProtocol.ProfileBase(profile), 1, cancellationToken).ConfigureAwait(false))[0]);
        List<DpiStage> stages = [];
        for (int stage = 0; stage < RedragonProtocol.StageCount; stage++)
        {
            byte[] slot = await ReadAsync(RedragonProtocol.SlotAddress(profile, stage), RedragonProtocol.SlotLength, cancellationToken).ConfigureAwait(false);
            stages.Add(RedragonProtocol.DecodeStage(slot, _model));
        }

        byte[] polling = await ReadAsync(RedragonProtocol.PollAddressOf(profile), 1, cancellationToken).ConfigureAwait(false);
        return new MouseStatus(null, new BatteryStatus(null, false), stages, activeStage, RedragonProtocol.DecodePollingRate(polling[0]), _model.Limits, []);
    }

    // Wired only: there is no receiver.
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
        Task.FromException(new CommandRejectedException("Writes are disabled: Redragon has not been validated on real hardware."));

    private async Task<byte[]> ReadAsync(ushort address, byte length, CancellationToken cancellationToken) =>
        await TryReadAsync(address, length, cancellationToken).ConfigureAwait(false)
            ?? throw new DeviceNotRespondingException($"Redragon did not answer the read of {length} bytes at 0x{address:X4}.");

    /// <summary>The data of a valid reply; null when the mouse answered something else.</summary>
    private async Task<byte[]?> TryReadAsync(ushort address, byte length, CancellationToken cancellationToken)
    {
        await _oneCommandAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await _transport.SetFeatureAsync(RedragonProtocol.BuildRead(address, length), cancellationToken).ConfigureAwait(false);
            byte[] response = await _transport.GetFeatureAsync(RedragonProtocol.ReportId, cancellationToken).ConfigureAwait(false);
            return RedragonProtocol.ParseReply(response, address, length, _model.ReplyAddressBase);
        }
        finally
        {
            _ = _oneCommandAtATime.Release();
        }
    }
}
