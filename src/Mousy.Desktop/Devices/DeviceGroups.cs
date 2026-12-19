namespace Mousy.Desktop.Devices;

/// <summary>
/// One device as the home page shows it. ReceiverOwner is the snapshot whose Receiver belongs with this device: the device
/// itself for a mouse read through its receiver, the paired receiver for a mouse on its cable, null otherwise.
/// </summary>
internal sealed record DeviceGroup(DeviceSnapshot Device, DeviceSnapshot? ReceiverOwner);

/// <summary>Groups snapshots for the home page: a receiver whose mouse is on its cable joins that mouse instead of standing alone.</summary>
internal static class DeviceGroups
{
    public static IReadOnlyList<DeviceGroup> From(IReadOnlyList<DeviceSnapshot> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        return [.. snapshots
            .Where(snapshot => !snapshot.IsMouseOnCable || CabledMouseOf(snapshot, snapshots) is null)
            .Select(snapshot => new DeviceGroup(snapshot, ReceiverOwnerOf(snapshot, snapshots)))];
    }

    private static DeviceSnapshot? ReceiverOwnerOf(DeviceSnapshot snapshot, IReadOnlyList<DeviceSnapshot> snapshots) => snapshot switch
    {
        { IsMouseOnCable: true } => null,
        { Receiver: not null } => snapshot,
        _ => snapshots.FirstOrDefault(other => other.IsMouseOnCable && CabledMouseOf(other, snapshots)?.Device.Id == snapshot.Device.Id),
    };

    private static DeviceSnapshot? CabledMouseOf(DeviceSnapshot receiver, IReadOnlyList<DeviceSnapshot> snapshots) =>
        snapshots.FirstOrDefault(other => other.Device.VendorId == receiver.Device.VendorId
            && other.Device.ProductId == receiver.Receiver?.PairedProductId
            && other.Mouse is not null);
}
