namespace Mousy.Core.Protocols.Keychron;

/// <summary>
/// Keychron mice on their cable (vendor 0x3434, Launcher's "8k" protocol on usage page FFC1). Claims only a mouse whose
/// product id is in the model table, so a Keychron keyboard or a shared Link receiver is never opened.
/// </summary>
public sealed class KeychronFamily : IMouseFamily
{
    private const ushort KeychronVendorId = 0x3434;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != KeychronVendorId
            || device.Kind != DeviceKind.Mouse
            || !KeychronProtocol.Models.TryGetValue(device.ProductId, out KeychronModel? model)
            || device.Interfaces.FirstOrDefault(KeychronDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new KeychronDriver(opener.OpenReports([config]), model);
    }
}
