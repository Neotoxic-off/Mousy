namespace Mousy.Core;

/// <summary>
/// Lamzu mice and receivers on the CompX page/command protocol, the one the WLMOUSE driver speaks (WlMouseFamily).
/// Ids, polling rates and DPI ceilings: OpenMouse mouse-protocol src/lamzu/index.ts lines 74-77 and 185-236 (commit
/// 69cc6b9, AGPL-3.0). Its generic Lamzu driver (src/drivers/lamzu/hid.ts lines 128-160) sends WLMOUSE's commands to
/// target 0x02, with DPI in steps of 50. Left out: the Atlantis Mini 4K on vendor 0x3554 (report-8 flash protocol).
/// </summary>
public static partial class DeviceCatalog
{
    // The CompX ODM id older Lamzu models share with CRDRAKO and Attack Shark, then Lamzu's own id since the Inca.
    private const ushort LamzuOdmVendorId = 0x373E;
    private const ushort LamzuVendorId = 0x37B0;
    private const int LamzuMinDpi = 50;
    private const int LamzuDpiStep = 50;
    private const int LamzuMaxDpi = 30000;
    private const int Lamzu54H20MaxDpi = 50000;

    // Members below are expression-bodied, not fields: All reads them, and the field initializers of the files of a
    // partial class run in no set order.
    private static (KnownDevice Device, MouseLimits Limits)[] CompxModels =>
    [
        LamzuOdm(0x001C, "Lamzu Maya X", WiredConnection, OneKRates()),
        LamzuOdm(0x001D, "Lamzu Maya X", "1K receiver", OneKRates()),
        LamzuOdm(0x001E, "Lamzu Maya X", "8K receiver", EightKRates()),
        LamzuOdm(0x0016, "Lamzu Maya X V2", "8K receiver", EightKRates()),
        Lamzu(0x001F, "Lamzu Maya X V2", WiredConnection, OneKRates()),
        Lamzu(0x0011, "Lamzu Maya", WiredConnection, OneKRates()),
        Lamzu(0x0013, "Lamzu Maya", "1K receiver", OneKRates()),
        Lamzu(0x0015, "Lamzu Maya", "8K receiver", EightKRates()),
        Lamzu(0x0009, "Lamzu Inca", WiredConnection, OneKRates()),
        Lamzu(0x000F, "Lamzu Inca", "1K receiver", OneKRates()),
        Lamzu(0x0010, "Lamzu Inca", "8K receiver", EightKRates()),
        Lamzu(0x0017, "Lamzu Thorn", WiredConnection, OneKRates()),
        Lamzu(0x0019, "Lamzu Thorn", "1K receiver", OneKRates()),
        Lamzu(0x001B, "Lamzu Thorn", "8K receiver", EightKRates()),
        Lamzu(0x0021, "Lamzu Thorn V2", WiredConnection, OneKRates()),
        Lamzu(0x0023, "Lamzu Thorn V2", "8K receiver", EightKRates()),
        Lamzu(0x0030, "Lamzu Thorn V2 (54H20)", WiredConnection, EightKRates(Lamzu54H20MaxDpi)),
        Lamzu(0x0032, "Lamzu Thorn V2 (54H20)", "8K receiver", EightKRates(Lamzu54H20MaxDpi)),
        Lamzu(0x002E, "Lamzu 8K receiver", "8K receiver, shared by Maya M and Thorn V2", EightKRates(Lamzu54H20MaxDpi)),
        Lamzu(0x0028, "Lamzu Atlantis Mini", WiredConnection, OneKRates()),
        Lamzu(0x002B, "Lamzu Atlantis Mini", "1K receiver", OneKRates()),
        Lamzu(0x002A, "Lamzu Atlantis Mini", "8K receiver", EightKRates()),
        Lamzu(0x0001, "Lamzu Aurora 8K receiver", "8K receiver, shared by Lamzu models", EightKRates()),
        Lamzu(0x0003, "Lamzu Aurora 1K receiver", "1K receiver, shared by Lamzu models", OneKRates()),
    ];

    private static IEnumerable<KnownDevice> CompxMice => CompxModels.Select(model => model.Device);

    // The settings the generic Lamzu driver reads (hid.ts lines 345-379). Turbo, angle tuning, profiles, buttons and
    // receiver screens are WLMOUSE reads it never sends. Macros stay blocked as on WLMOUSE.
    private static IReadOnlyList<FeatureSupport> LamzuFeatures =>
    [
        .. new[]
        {
            DeviceFeature.DpiStages,
            DeviceFeature.PollingRate,
            DeviceFeature.LiftOffDistance,
            DeviceFeature.Debounce,
            DeviceFeature.MotionSync,
            DeviceFeature.AngleSnapping,
            DeviceFeature.RippleControl,
            DeviceFeature.HyperMode,
            DeviceFeature.SleepTimeout,
        }.Select(feature => new FeatureSupport(feature, FeatureState.NotValidated)),
        new(DeviceFeature.Macros, FeatureState.Blocked),
    ];

    /// <summary>The DPI range and polling rates of a Lamzu model; null for any other device.</summary>
    internal static MouseLimits? CompxLimitsOf(ushort vendorId, ushort productId) =>
        CompxModels.Where(model => model.Device.VendorId == vendorId && model.Device.ProductId == productId)
            .Select(model => model.Limits)
            .FirstOrDefault();

    // RATES_1K and RATES_8K of index.ts lines 32-33.
    private static MouseLimits OneKRates() => new(LamzuMinDpi, LamzuMaxDpi, LamzuDpiStep, [125, 250, 500, 1000]);

    private static MouseLimits EightKRates(int maxDpi = LamzuMaxDpi) => new(LamzuMinDpi, maxDpi, LamzuDpiStep, [500, 1000, 2000, 4000, 8000]);

    private static (KnownDevice Device, MouseLimits Limits) LamzuOdm(ushort productId, string name, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, name, DeviceKind.Mouse, connection, LamzuFeatures), limits);

    private static (KnownDevice Device, MouseLimits Limits) Lamzu(ushort productId, string name, string connection, MouseLimits limits) =>
        (new(LamzuVendorId, productId, name, DeviceKind.Mouse, connection, LamzuFeatures), limits);
}
