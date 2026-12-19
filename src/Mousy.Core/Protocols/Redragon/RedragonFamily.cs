namespace Mousy.Core.Protocols.Redragon;

/// <summary>
/// Redragon mice on Holtek's RDCfg firmware (feature report 2 on usage page FFA0). Holtek's vendor id is shared by many
/// products, so only the product ids with a model row are claimed.
/// </summary>
public sealed class RedragonFamily : IMouseFamily
{
    private const ushort HoltekVendorId = 0x04D9;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != HoltekVendorId
            || !RedragonProtocol.Models.TryGetValue(device.ProductId, out RedragonModel? model)
            || device.Interfaces.FirstOrDefault(RedragonDriver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new RedragonDriver(opener.OpenFeature(config), model);
    }
}
