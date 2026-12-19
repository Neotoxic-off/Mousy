namespace Mousy.Core.Protocols.EndgameGear;

/// <summary>Endgame Gear mice on the OP1 8K config protocol (feature reports 0xA1 / 0xA0).</summary>
public sealed class EndgameOp1Family : IMouseFamily
{
    private const ushort EndgameGearVendorId = 0x3367;

    public IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.VendorId != EndgameGearVendorId || device.Interfaces.FirstOrDefault(EndgameOp1Driver.IsConfigInterface) is not { } config)
        {
            return null;
        }

        return new EndgameOp1Driver(opener.OpenFeature(config), delay);
    }
}
