using Mousy.Core.Protocols.Asus;
using Mousy.Core.Protocols.EndgameGear;
using Mousy.Core.Protocols.Finalmouse;
using Mousy.Core.Protocols.Glorious;
using Mousy.Core.Protocols.HyperX;
using Mousy.Core.Protocols.Keychron;
using Mousy.Core.Protocols.Logitech;
using Mousy.Core.Protocols.Ninjutso;
using Mousy.Core.Protocols.Razer;
using Mousy.Core.Protocols.Redragon;
using Mousy.Core.Protocols.Report8;
using Mousy.Core.Protocols.SteelSeries;
using Mousy.Core.Protocols.Vaxee;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core;

/// <summary>Picks the protocol family for a detected mouse and lets it open its configuration collection.</summary>
public static class MouseDrivers
{
    // One row per protocol family; the first that recognizes the device builds its driver.
    private static readonly IMouseFamily[] Families =
    [
        new WlMouseFamily(),
        new RazerFamily(),
        new VaxeeFamily(),
        new LogitechFamily(),
        new EndgameOp1Family(),
        new GloriousSinowealthFamily(),
        new NinjutsoFamily(),
        new RedragonFamily(),
        new FinalmouseFamily(),
        new KeychronFamily(),
        new AsusFamily(),
        new HyperXFamily(),
        new SteelSeriesFamily(),
        new Report8Family(),
    ];

    public static IMouseDriver? Create(DetectedDevice device, IHidOpener opener, Func<TimeSpan, CancellationToken, Task> delay)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(opener);
        if (device.Kind != DeviceKind.Mouse || device.Support == DeviceSupport.Unsupported)
        {
            return null;
        }

        return Families.Select(family => family.Create(device, opener, delay)).FirstOrDefault(driver => driver is not null);
    }

    /// <summary>The features validated on this model: the only ones its driver may write.</summary>
    public static HashSet<DeviceFeature> EditableFeatures(DetectedDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return [.. device.Features.Where(feature => feature.State == FeatureState.Editable).Select(feature => feature.Feature)];
    }
}
