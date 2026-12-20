namespace Mousy.Core;

/// <summary>
/// Models on the CompX page/command protocol, the one the WLMOUSE driver speaks (WlMouseFamily), with their limits.
/// Ids, polling rates and DPI ceilings: OpenMouse mouse-protocol src/lamzu/index.ts lines 32-34, 52-62, 63-135 and 185-236
/// (commit 69cc6b9, AGPL-3.0). Its generic Lamzu driver (src/drivers/lamzu/hid.ts lines 87-160) sends WLMOUSE's
/// commands to target 0x02, with DPI in steps of 50. Left out: the Atlantis Mini 4K on vendor 0x3554 (report-8 flash
/// protocol), models whose mouse answers on target 0x00 (CRDRAKO KO-ONE wired, LunaFury wired) and LunaFury (its own
/// DPI table, active stage and sleep codecs). docs/protocols/wlmouse.md section 7.
/// Only models with hardware proof are listed (user rule, 2026-12-20); the others wait in docs/protocols/wlmouse.md section 8.
/// </summary>
public static partial class DeviceCatalog
{
    // The CompX ODM id older Lamzu models share with CRDRAKO, Attack Shark, RAWM and Vancer, then Lamzu's own id
    // since the Inca.
    private const ushort LamzuOdmVendorId = 0x373E;
    private const ushort LamzuVendorId = 0x37B0;
    private const string LamzuBrand = "Lamzu";
    private const string VancerBrand = "Vancer";
    private const int CompxMinDpi = 50;
    private const int CompxDpiStep = 50;
    private const int CompxMaxDpi = 30000;
    private const int AttackSharkMaxDpi = 42000;

    // Members below are expression-bodied, not fields: All reads them, and the field initializers of the files of a
    // partial class run in no set order.
    private static (KnownDevice Device, string Brand, MouseLimits Limits)[] CompxModels =>
    [
        // Proof per row: Inca cable and 8K receiver, src/lamzu/index.ts lines 149-150; Aurora 8K receiver, lines 173-174.
        Lamzu(0x0009, "Lamzu Inca", WiredConnection, OneKRates()),
        Lamzu(0x0010, "Lamzu Inca", "8K receiver", EightKRates()),
        Lamzu(0x0001, "Lamzu Aurora 8K receiver", "8K receiver, shared by Lamzu models", EightKRates()),

        // Other brands on the shared ODM id, mouse on target 0x02: R5 Ultra, index.ts line 43; Akitsu Medium 3950, index.ts
        // lines 45-46 and captures/vancer-akitsu-medium.
        OdmBrand("Attack Shark", 0x0046, "R5 Ultra", WiredConnection, OneKRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x0047, "R5 Ultra", "8K receiver", FullRates(AttackSharkMaxDpi)),
        Vancer(0x0066, "Akitsu Medium 3950", WiredConnection, Limits(CompxMaxDpi, [500, 1000])),
        Vancer(0x0067, "Akitsu Medium 3950", "8K receiver", EightKRates()),
    ];

    private static IEnumerable<KnownDevice> CompxMice => CompxModels.Select(model => model.Device);

    // The settings the generic Lamzu driver reads (hid.ts lines 345-379). Turbo, angle tuning, profiles, buttons and
    // receiver screens are WLMOUSE reads it never sends. Macros stay blocked as on WLMOUSE.
    private static IReadOnlyList<FeatureSupport> CompxFeatures =>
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

    // The Arbiter Web HUB turns hyper mode off for the Akitsu, so the driver never reads it (index.ts lines 55-59).
    private static IReadOnlyList<FeatureSupport> VancerFeatures => [.. CompxFeatures.Where(feature => feature.Feature != DeviceFeature.HyperMode)];

    /// <summary>The DPI range and polling rates of a model of the CompX table; null for any other device.</summary>
    internal static MouseLimits? CompxLimitsOf(ushort vendorId, ushort productId) =>
        CompxModels.Where(model => model.Device.VendorId == vendorId && model.Device.ProductId == productId)
            .Select(model => model.Limits)
            .FirstOrDefault();

    // The brand of a CompX row: several brands share the ODM vendor id, so its Brands row cannot name them all.
    private static string? CompxBrandOf(ushort vendorId, ushort productId) =>
        CompxModels.Where(model => model.Device.VendorId == vendorId && model.Device.ProductId == productId)
            .Select(model => model.Brand)
            .FirstOrDefault();

    // RATES_1K, RATES_8K and RATES_8K_FULL of index.ts lines 32-34.
    private static MouseLimits OneKRates(int maxDpi = CompxMaxDpi) => Limits(maxDpi, [125, 250, 500, 1000]);

    private static MouseLimits EightKRates(int maxDpi = CompxMaxDpi) => Limits(maxDpi, [500, 1000, 2000, 4000, 8000]);

    private static MouseLimits FullRates(int maxDpi = CompxMaxDpi) => Limits(maxDpi, [125, 250, 500, 1000, 2000, 4000, 8000]);

    private static MouseLimits Limits(int maxDpi, int[] pollingRatesHz) => new(CompxMinDpi, maxDpi, CompxDpiStep, pollingRatesHz);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) Lamzu(ushort productId, string name, string connection, MouseLimits limits) =>
        (new(LamzuVendorId, productId, name, DeviceKind.Mouse, connection, CompxFeatures), LamzuBrand, limits);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) OdmBrand(
        string brand, ushort productId, string model, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, $"{brand} {model}", DeviceKind.Mouse, connection, CompxFeatures), brand, limits);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) Vancer(ushort productId, string model, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, $"{VancerBrand} {model}", DeviceKind.Mouse, connection, VancerFeatures), VancerBrand, limits);
}
