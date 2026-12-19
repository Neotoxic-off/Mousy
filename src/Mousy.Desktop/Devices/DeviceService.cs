using CommunityToolkit.Mvvm.Messaging;
using Mousy.Core;

namespace Mousy.Desktop.Devices;

/// <summary>
/// A detected device with what its driver could read; Problem says why the last read or write failed. Receiver is null
/// for a wired mouse; IsMouseAsleep is set when the mouse did not answer (Mouse then holds the last values read).
/// IsMouseOnCable is set on a receiver whose paired mouse is plugged in by cable: that mouse has its own snapshot.
/// </summary>
internal sealed record DeviceSnapshot(
    DetectedDevice Device,
    MouseStatus? Mouse,
    string? Problem,
    ReceiverStatus? Receiver = null,
    bool IsMouseAsleep = false,
    bool IsMouseOnCable = false)
{
    // By device id, not Device: each enumeration builds new interface lists, which records compare by reference.
    public bool Equals(DeviceSnapshot? other) =>
        other is not null
        && Device.Id == other.Device.Id
        && Mouse == other.Mouse
        && Problem == other.Problem
        && Receiver == other.Receiver
        && IsMouseAsleep == other.IsMouseAsleep
        && IsMouseOnCable == other.IsMouseOnCable;

    public override int GetHashCode() => HashCode.Combine(Device.Id, Mouse, Problem, Receiver, IsMouseAsleep, IsMouseOnCable);

    public bool SameExceptBattery(DeviceSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Mouse is { } mouse && other.Mouse is { } otherMouse
            ? Equals(other with { Mouse = otherMouse with { Battery = mouse.Battery } })
            : Equals(other);
    }
}

/// <summary>The one place that knows which keyboards and mice are plugged in. Shared by the app and the widget provider.</summary>
internal sealed class DeviceService(
    Func<IReadOnlyList<HidInterfaceInfo>> enumerate,
    IHidOpener open,
    IMessenger messenger) : IDisposable
{
    private const string AsleepShowingLastValues = "Asleep or out of range: showing the last values read.";

    private readonly SemaphoreSlim _oneRefreshAtATime = new(1, 1);
    private IReadOnlyList<DeviceSnapshot> _snapshots = [];

    public IReadOnlyList<DeviceSnapshot> Snapshots => Volatile.Read(ref _snapshots);

    /// <summary>Reads every device again; sends DevicesChangedMessage only when something changed.</summary>
    public async Task RefreshAsync(CancellationToken cancellationToken)
    {
        bool changed;
        await _oneRefreshAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            IReadOnlyList<DetectedDevice> devices = DeviceDetector.Detect(enumerate());
            DeviceSnapshot[] snapshots = await Task.WhenAll(devices.Select(device => ReadAsync(device, devices, cancellationToken))).ConfigureAwait(false);
            changed = !snapshots.SequenceEqual(Snapshots);
            Volatile.Write(ref _snapshots, snapshots);
        }
        finally
        {
            _ = _oneRefreshAtATime.Release();
        }

        if (changed)
        {
            _ = messenger.Send(new DevicesChangedMessage());
        }
    }

    /// <summary>Runs one change on the mouse or its receiver, then replaces this device's snapshot with what they report back.</summary>
    public async Task ChangeMouseAsync(DeviceSnapshot snapshot, Func<IMouseDriver, CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        await _oneRefreshAtATime.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            // A page may hold an older snapshot (kept when only the battery changed): write through the latest one.
            DeviceSnapshot current = Snapshots.FirstOrDefault(known => known.Device.Id == snapshot.Device.Id) ?? snapshot;
            DeviceSnapshot updated = await WriteAsync(current, change, cancellationToken).ConfigureAwait(false);
            Volatile.Write(ref _snapshots, [.. Snapshots.Select(current => current.Device.Id == updated.Device.Id ? updated : current)]);
        }
        finally
        {
            _ = _oneRefreshAtATime.Release();
        }

        _ = messenger.Send(new DevicesChangedMessage());
    }

    public void Dispose() => _oneRefreshAtATime.Dispose();

    // The view models offer only valid choices of Editable features, so the driver has nothing to reject: only device I/O can fail.
    private async Task<DeviceSnapshot> WriteAsync(DeviceSnapshot snapshot, Func<IMouseDriver, CancellationToken, Task> change, CancellationToken cancellationToken)
    {
        try
        {
            using IMouseDriver driver = MouseDrivers.Create(snapshot.Device, open, Task.Delay)
                ?? throw new InvalidOperationException($"No mouse driver for {snapshot.Device.Id}.");
            await change(driver, cancellationToken).ConfigureAwait(false);
            ReceiverStatus? receiver = await driver.ReadReceiverAsync(cancellationToken).ConfigureAwait(false);
            if (snapshot.IsMouseOnCable)
            {
                return snapshot with { Receiver = receiver, Problem = null };
            }

            MouseStatus? mouse = await driver.ReadStatusAsync(cancellationToken).ConfigureAwait(false);

            // A receiver setting can be written while the mouse sleeps: keep what the receiver just reported.
            return mouse is null
                ? snapshot with { Problem = AsleepShowingLastValues, Receiver = receiver, IsMouseAsleep = true }
                : new DeviceSnapshot(snapshot.Device, mouse, null, receiver);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // DeviceNotRespondingException is an IOException: the mouse fell asleep during the write.
            return exception is DeviceNotRespondingException
                ? snapshot with { Problem = "Asleep or out of range: move it, then try again.", IsMouseAsleep = true }
                : snapshot with { Problem = $"Write failed: {exception.Message}" };
        }
    }

    private async Task<DeviceSnapshot> ReadAsync(DetectedDevice device, IReadOnlyList<DetectedDevice> plugged, CancellationToken cancellationToken)
    {
        // The receiver answers while the mouse sleeps, so it is read first.
        ReceiverStatus? receiver = null;
        try
        {
            using IMouseDriver? driver = MouseDrivers.Create(device, open, Task.Delay);
            if (driver is null)
            {
                return new DeviceSnapshot(device, null, null);
            }

            receiver = await driver.ReadReceiverAsync(cancellationToken).ConfigureAwait(false);
            if (IsPluggedByCable(device, receiver, plugged))
            {
                // The paired mouse is read through its cable; through the receiver it would only look asleep.
                return new DeviceSnapshot(device, null, null, receiver, IsMouseOnCable: true);
            }

            MouseStatus? mouse = await driver.ReadStatusAsync(cancellationToken).ConfigureAwait(false);
            return mouse is null ? Asleep(device, receiver) : new DeviceSnapshot(device, mouse, null, receiver);
        }
        catch (Exception exception) when (exception is IOException or InvalidDataException)
        {
            // One unreachable device (unplugged, unexpected reply) must not hide the others; a mouse falling asleep mid-read is asleep.
            return exception is DeviceNotRespondingException
                ? Asleep(device, receiver)
                : new DeviceSnapshot(device, null, $"Read failed: {exception.Message}", receiver);
        }
    }

    private static bool IsPluggedByCable(DetectedDevice device, ReceiverStatus? receiver, IReadOnlyList<DetectedDevice> plugged) =>
        receiver?.PairedProductId is { } paired
        && plugged.Any(other => other.VendorId == device.VendorId && other.ProductId == paired && other.ProductId != device.ProductId);

    // A wireless mouse sleeps after a few idle minutes: keep showing what it reported last.
    private DeviceSnapshot Asleep(DetectedDevice device, ReceiverStatus? receiver)
    {
        MouseStatus? lastKnown = Snapshots.FirstOrDefault(known => known.Device.Id == device.Id)?.Mouse;
        string problem = lastKnown is null ? "Asleep or out of range: move it to wake it up." : AsleepShowingLastValues;
        return new DeviceSnapshot(device, lastKnown, problem, receiver, IsMouseAsleep: true);
    }
}
