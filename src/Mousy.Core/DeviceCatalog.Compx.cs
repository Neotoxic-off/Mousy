namespace Mousy.Core;

/// <summary>
/// Models on the CompX page/command protocol, the one the WLMOUSE driver speaks (WlMouseFamily), with their limits.
/// Ids, polling rates and DPI ceilings: OpenMouse mouse-protocol src/lamzu/index.ts lines 32-34, 52-62, 63-135 and 185-236
/// (commit 69cc6b9, AGPL-3.0). Its generic Lamzu driver (src/drivers/lamzu/hid.ts lines 87-160) sends WLMOUSE's
/// commands to target 0x02, with DPI in steps of 50. Left out: the Atlantis Mini 4K on vendor 0x3554 (report-8 flash
/// protocol), models whose mouse answers on target 0x00 (CRDRAKO KO-ONE wired, LunaFury wired) and LunaFury (its own
/// DPI table, active stage and sleep codecs). docs/protocols/wlmouse.md section 7.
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
    private const int Compx54H20MaxDpi = 50000;
    private const int AttackSharkMaxDpi = 42000;
    private const int RawmMaxDpi = 45000;
    private const int Akitsu3395MaxDpi = 26000;

    // Members below are expression-bodied, not fields: All reads them, and the field initializers of the files of a
    // partial class run in no set order.
    private static (KnownDevice Device, string Brand, MouseLimits Limits)[] CompxModels =>
    [
        // WLMOUSE_MAX_POLLING_HZ of OpenMouse src/drivers/vendors.ts: the only WLMOUSE id capped below 8000 Hz.
        (WlMouse(0xA882, "WLMOUSE 1K receiver", "1K receiver, shared by every model but Huan, Huan M and Beast X V2"), "WLMOUSE", OneKRates()),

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
        Lamzu(0x0030, "Lamzu Thorn V2 (54H20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0032, "Lamzu Thorn V2 (54H20)", "8K receiver", EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x002E, "Lamzu 8K receiver", "8K receiver, shared by Maya M and Thorn V2", EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0028, "Lamzu Atlantis Mini", WiredConnection, OneKRates()),
        Lamzu(0x002B, "Lamzu Atlantis Mini", "1K receiver", OneKRates()),
        Lamzu(0x002A, "Lamzu Atlantis Mini", "8K receiver", EightKRates()),
        Lamzu(0x0001, "Lamzu Aurora 8K receiver", "8K receiver, shared by Lamzu models", EightKRates()),
        Lamzu(0x0003, "Lamzu Aurora 1K receiver", "1K receiver, shared by Lamzu models", OneKRates()),

        // The rest of LAMZU_INCA_PRODUCTS (index.ts lines 185-236).
        Lamzu(0x0005, "Lamzu Tachi", WiredConnection, OneKRates()),
        Lamzu(0x000B, "Lamzu Tachi", "1K receiver", OneKRates()),
        Lamzu(0x000C, "Lamzu Tachi", "8K receiver", EightKRates()),
        Lamzu(0x0007, "Lamzu Paro Aurora", WiredConnection, OneKRates()),
        Lamzu(0x000D, "Lamzu Paro Aurora", "1K receiver", OneKRates()),
        Lamzu(0x000E, "Lamzu Paro Aurora", "8K receiver", EightKRates()),
        Lamzu(0x001C, "Lamzu Tachi Lite", WiredConnection, OneKRates()),
        Lamzu(0x001E, "Lamzu Tachi Lite", "8K receiver", EightKRates()),
        Lamzu(0x0025, "Lamzu Atlantis OG Champion", WiredConnection, OneKRates()),
        Lamzu(0x0027, "Lamzu Atlantis OG Champion", "8K receiver", EightKRates()),
        Lamzu(0x002C, "Lamzu Maya M (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x0034, "Lamzu DM198 (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x0036, "Lamzu Aurora 54H20 8K receiver", "8K receiver", EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0038, "Lamzu DM198_OP (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x003A, "Lamzu Maya X (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x003B, "Lamzu Maya X (54H20)", "8K receiver", EightKRates()),
        Lamzu(0x003C, "Lamzu Maya (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x003E, "Lamzu Atlantis Mini (54H20)", WiredConnection, EightKRates()),
        Lamzu(0x003F, "Lamzu Atlantis Mini (54H20)", "8K receiver", Limits(CompxMaxDpi, [125, 500, 1000, 2000, 4000, 8000])),
        Lamzu(0x0040, "Lamzu Thorn V2 (54H20 3955)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0042, "Lamzu Orcus", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0044, "Lamzu Maya X (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0046, "Lamzu Mini (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0054, "Lamzu Mini (LM20)", "8K receiver", EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0048, "Lamzu Aurora LM20 8K receiver", "8K receiver", EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0050, "Lamzu Maya (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0052, "Lamzu Maya M (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0056, "Lamzu Orcus V2 (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x0058, "Lamzu LX11 (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),
        Lamzu(0x005A, "Lamzu Inca V2 (LM20)", WiredConnection, EightKRates(Compx54H20MaxDpi)),

        // Other brands on the shared ODM id, in LAMZU_PRODUCTS (index.ts lines 63-135) with the mouse on target 0x02.
        OdmBrand("CRDRAKO", 0x006B, "KO-ONE", "8K receiver", FullRates()),
        OdmBrand("Attack Shark", 0x0046, "R5 Ultra", WiredConnection, OneKRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x0047, "R5 Ultra", "8K receiver", FullRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x0021, "R6", WiredConnection, OneKRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x0022, "R6", "8K receiver", FullRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x003A, "R8", WiredConnection, OneKRates(AttackSharkMaxDpi)),
        OdmBrand("Attack Shark", 0x003B, "R8", "8K receiver", FullRates(AttackSharkMaxDpi)),
        OdmBrand("RAWM", 0x0098, "Leviathan V4 GT", WiredConnection, FullRates(RawmMaxDpi)),
        OdmBrand("RAWM", 0x0099, "Leviathan V4 GT", "8K receiver", FullRates(RawmMaxDpi)),
        Vancer(0x0066, "Akitsu Medium 3950", WiredConnection, Limits(CompxMaxDpi, [500, 1000])),
        Vancer(0x0067, "Akitsu Medium 3950", "8K receiver", EightKRates()),
        Vancer(0x0009, "Akitsu 3395", WiredConnection, Limits(Akitsu3395MaxDpi, [500, 1000])),
        Vancer(0x000A, "Akitsu 3395", "8K receiver", EightKRates(Akitsu3395MaxDpi)),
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

    private static (KnownDevice Device, string Brand, MouseLimits Limits) LamzuOdm(ushort productId, string name, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, name, DeviceKind.Mouse, connection, CompxFeatures), LamzuBrand, limits);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) Lamzu(ushort productId, string name, string connection, MouseLimits limits) =>
        (new(LamzuVendorId, productId, name, DeviceKind.Mouse, connection, CompxFeatures), LamzuBrand, limits);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) OdmBrand(
        string brand, ushort productId, string model, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, $"{brand} {model}", DeviceKind.Mouse, connection, CompxFeatures), brand, limits);

    private static (KnownDevice Device, string Brand, MouseLimits Limits) Vancer(ushort productId, string model, string connection, MouseLimits limits) =>
        (new(LamzuOdmVendorId, productId, $"{VancerBrand} {model}", DeviceKind.Mouse, connection, VancerFeatures), VancerBrand, limits);
}
