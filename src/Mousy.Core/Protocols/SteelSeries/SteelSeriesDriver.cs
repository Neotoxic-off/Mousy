namespace Mousy.Core.Protocols.SteelSeries;

/// <summary>
/// SteelSeries mice over output and input reports (report id 0) on their vendor-defined configuration collection.
/// Read-only: battery and firmware where the model answers them. DPI and polling are write-only on these mice, so the
/// status carries no DPI stage and 0 Hz; every setter fails and the command policy forbids every write.
/// </summary>
public sealed class SteelSeriesDriver : IMouseDriver
{
    // rivalcfg's USB interface ("endpoint": 3) for every model Mousy lists.
    private const int ConfigInterfaceNumber = 3;

    // rivalcfg waits 200 ms for each reply (mouse.py firmware_version_tuple and battery).
    private static readonly TimeSpan ReplyTimeout = TimeSpan.FromMilliseconds(200);

    // Nothing to offer: DPI and polling cannot be read, and no write is allowed.
    private static readonly MouseLimits NoLimits = new(0, 0, 0, []);

    private readonly GuardedReportTransport _transport;
    private readonly SteelSeriesModel _model;
    private readonly int _reportLength;
    private readonly bool _isReceiver;

    /// <summary>reportLength: the configuration collection's output report length. isReceiver: the USB device is a 2.4 GHz receiver.</summary>
    internal SteelSeriesDriver(IHidReportTransport transport, SteelSeriesModel model, int reportLength, bool isReceiver)
    {
        _transport = new GuardedReportTransport(transport, new SteelSeriesCommandPolicy(model, reportLength));
        _model = model;
        _reportLength = reportLength;
        _isReceiver = isReceiver;
    }

    /// <summary>A vendor-defined collection on USB interface 3 with output and input reports.</summary>
    public static bool IsConfigInterface(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        return collection.IsVendorDefined
            && collection.InterfaceNumber == ConfigInterfaceNumber
            && collection.OutputReportLength >= SteelSeriesProtocol.MinimumReportLength
            && collection.InputReportLength >= SteelSeriesProtocol.MinimumReportLength;
    }

    public async Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken)
    {
        // A model's first read tells whether the mouse is awake: no answer means asleep or out of range.
        BatteryStatus battery = new(null, IsCharging: false);
        if (_model.Battery is { } batteryRead)
        {
            if (await TryReadAsync(batteryRead, cancellationToken).ConfigureAwait(false) is not { } answer)
            {
                return null;
            }

            battery = answer;
        }

        string? firmware = _model.Firmware is { } firmwareRead ? await TryReadAsync(firmwareRead, cancellationToken).ConfigureAwait(false) : null;
        if (_model.Battery is null && firmware is null)
        {
            return null;
        }

        return new MouseStatus(firmware, battery, [], ActiveDpiStage: 0, PollingRateHz: 0, NoLimits, []);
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
        Task.FromException(new CommandRejectedException("Writes are disabled: SteelSeries mice have not been validated on real hardware."));

    /// <summary>The decoded reply; null when no input report long enough came within the timeout.</summary>
    private async Task<T?> TryReadAsync<T>(SteelSeriesRead<T> read, CancellationToken cancellationToken)
        where T : class
    {
        byte[] request = SteelSeriesProtocol.BuildRequest(read.Command, _reportLength);
        byte[]? report = await _transport.ExchangeAsync(
            request, candidate => SteelSeriesProtocol.ReplyData(candidate, read.ReplyLength) is not null, ReplyTimeout, cancellationToken).ConfigureAwait(false);
        return report is null || SteelSeriesProtocol.ReplyData(report, read.ReplyLength) is not { } data ? null : read.Decode(data);
    }
}
