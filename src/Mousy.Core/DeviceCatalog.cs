namespace Mousy.Core;

public static partial class DeviceCatalog
{
    /// <summary>KnownDevice.Connection of a cable link; every other connection is a wireless receiver.</summary>
    public const string WiredConnection = "Wired";

    private const ushort EndgameGearVendorId = 0x3367;
    private const ushort WlMouseVendorId = 0x36A7;

    // The 1 kHz model's wire protocol lives in the vendor's native DevicePlus.dll; the 8k model's spec does not apply.
    private static readonly IReadOnlyList<FeatureSupport> Kb65He =
    [
        new(DeviceFeature.ActuationPoint, FeatureState.ProtocolUnknown),
        new(DeviceFeature.RapidTrigger, FeatureState.ProtocolUnknown),
        new(DeviceFeature.Socd, FeatureState.ProtocolUnknown),
        new(DeviceFeature.DynamicKeystroke, FeatureState.ProtocolUnknown),
        new(DeviceFeature.KeyRemap, FeatureState.ProtocolUnknown),
        new(DeviceFeature.Lighting, FeatureState.ProtocolUnknown),
    ];

    // Validated 2026-12-19 on the Beast Miao 8K receiver: written, read back, then restored (docs/protocols/wlmouse.md, Unknowns).
    // Validated 2026-12-19 on the Beast Miao (mouse firmware 2.11), wired and through its 8K receiver (firmware 2.6):
    // write, read back, restore; turbo with hyper mode on (docs/protocols/wlmouse.md, Unknowns).
    // Profiles and ButtonRemap have their driver and UI: they join this set once validated the same way.
    private static readonly HashSet<DeviceFeature> BeastMiaoValidated =
    [
        DeviceFeature.DpiStages,
        DeviceFeature.PollingRate,
        DeviceFeature.LiftOffDistance,
        DeviceFeature.Debounce,
        DeviceFeature.MotionSync,
        DeviceFeature.AngleSnapping,
        DeviceFeature.RippleControl,
        DeviceFeature.HyperMode,
        DeviceFeature.TurboMode,
        DeviceFeature.AngleTuning,
        DeviceFeature.SleepTimeout,
        DeviceFeature.ButtonCombinations,
        DeviceFeature.Profiles,
        DeviceFeature.ButtonRemap,
    ];

    // Mouse settings every WLMOUSE link has; receivers add their screen settings.
    private static readonly DeviceFeature[] WlMouseSettings =
    [
        DeviceFeature.DpiStages,
        DeviceFeature.PollingRate,
        DeviceFeature.LiftOffDistance,
        DeviceFeature.Debounce,
        DeviceFeature.MotionSync,
        DeviceFeature.AngleSnapping,
        DeviceFeature.RippleControl,
        DeviceFeature.HyperMode,
        DeviceFeature.TurboMode,
        DeviceFeature.AngleTuning,
        DeviceFeature.SleepTimeout,
        DeviceFeature.ButtonCombinations,
        DeviceFeature.ButtonRemap,
        DeviceFeature.Profiles,
    ];

    private static readonly DeviceFeature[] WlMouseReceiverSettings =
        [DeviceFeature.ReceiverScreen, DeviceFeature.ReceiverDefaultScreen, DeviceFeature.ReceiverDoubleTap];

    /// <summary>
    /// Ids: KB65HE from kb65he-linux (README line 39; 5035/5036 are the 8k model, another firmware, left out).
    /// WLMOUSE from gm.wlmouse.gg/Config/env-models.json (every entry IsNewProtocol 1) and OpenMouse vendors.ts lines 911-936.
    /// Left out: Beast X 4K (report 4 with CRC-16, another protocol) and other brands on the same framing (other command sets).
    /// </summary>
    public static IReadOnlyList<KnownDevice> All { get; } =
    [
        new(EndgameGearVendorId, 0x5025, "Endgame Gear KB65HE", DeviceKind.Keyboard, WiredConnection, Kb65He),
        new(EndgameGearVendorId, 0x5026, "Endgame Gear KB65HE", DeviceKind.Keyboard, WiredConnection, Kb65He),

        WlMouse(0xA866, "WLMOUSE Beast Miao", "8K receiver", BeastMiaoValidated),
        WlMouse(0xA867, "WLMOUSE Beast Miao", WiredConnection, BeastMiaoValidated),
        WlMouse(0xA864, "WLMOUSE Huan", WiredConnection),
        WlMouse(0xA863, "WLMOUSE Huan", "8K receiver, shared with Huan M"),
        WlMouse(0xA859, "WLMOUSE Huan M", WiredConnection),
        WlMouse(0xA873, "WLMOUSE Strider", WiredConnection),
        WlMouse(0xA872, "WLMOUSE Strider", "8K receiver"),
        WlMouse(0xA875, "WLMOUSE Ying", WiredConnection),
        WlMouse(0xA874, "WLMOUSE Ying", "8K receiver"),
        WlMouse(0xA879, "WLMOUSE Sword X", WiredConnection),
        WlMouse(0xA878, "WLMOUSE Sword X", "8K receiver"),
        WlMouse(0xA886, "WLMOUSE Beast Mini", WiredConnection),
        WlMouse(0xA885, "WLMOUSE Beast Mini", "8K receiver"),
        WlMouse(0xA869, "WLMOUSE Beast Mini Pro", WiredConnection),
        WlMouse(0xA868, "WLMOUSE Beast Mini Pro", "8K receiver"),
        WlMouse(0xA881, "WLMOUSE Beast Max", WiredConnection),
        WlMouse(0xA880, "WLMOUSE Beast Max", "8K receiver"),
        WlMouse(0xA884, "WLMOUSE Beast X", WiredConnection),
        WlMouse(0xA883, "WLMOUSE Beast X", "8K receiver"),
        WlMouse(0xA871, "WLMOUSE Beast X Pro", WiredConnection),
        WlMouse(0xA870, "WLMOUSE Beast X Pro", "8K receiver"),
        WlMouse(0xA861, "WLMOUSE Beast G", WiredConnection),
        WlMouse(0xA860, "WLMOUSE Beast G", "8K receiver"),

        // OpenMouse handles an extended status block on this model (src/wlmouse/beast-x-v2.ts): reads may report a problem.
        WlMouse(0xA857, "WLMOUSE Beast X V2", WiredConnection),
        WlMouse(0xA856, "WLMOUSE Beast X V2", "8K receiver"),
        .. RazerMice,
        .. CompxMice,
        .. VaxeeMice,
        .. LogitechMice,
        .. EndgameGearMice,
        .. GloriousMice,
        .. NinjutsoMice,
        .. RedragonMice,
        .. FinalmouseMice,
        .. KeychronMice,
        .. AsusMice,
        .. HyperXMice,
        .. SteelSeriesMice,
        .. Report8Mice,
    ];

    // One row per USB vendor id in the catalog; a new brand is a new row.
    private static readonly Dictionary<ushort, string> Brands = new()
    {
        [EndgameGearVendorId] = "Endgame Gear",
        [WlMouseVendorId] = "WLMOUSE",
        [RazerVendorId] = "Razer",
        [LamzuOdmVendorId] = "Lamzu",
        [LamzuVendorId] = "Lamzu",
        [VaxeeVendorId] = "VAXEE",
        [LogitechVendorId] = "Logitech",
        [GloriousVendorId] = "Glorious",
        [NinjutsoVendorId] = "Ninjutso",
        [HoltekVendorId] = "Redragon",
        [FinalmouseVendorId] = "Finalmouse",
        [KeychronVendorId] = "Keychron",
        [AsusVendorId] = "ASUS",
        [HpVendorId] = "HyperX",
        [SteelSeriesVendorId] = "SteelSeries",
        [PulsarVendorId] = "Pulsar",
        [VxeVendorId] = "VXE",
        [GWolvesVendorId] = "G-Wolves",
    };

    /// <summary>The brand a vendor id sells under; every vendor in the catalog has one.</summary>
    public static string BrandOf(ushort vendorId) => Brands.TryGetValue(vendorId, out string? brand)
        ? brand
        : throw new ArgumentOutOfRangeException(nameof(vendorId), vendorId, "Vendor not in the catalog.");

    /// <summary>The brand a catalog device sells under: its CompX row's on the ODM id several brands share, else its vendor's.</summary>
    public static string BrandOf(KnownDevice device)
    {
        ArgumentNullException.ThrowIfNull(device);
        return CompxBrandOf(device.VendorId, device.ProductId) ?? BrandOf(device.VendorId);
    }

    public static KnownDevice? Find(ushort vendorId, ushort productId) =>
        All.FirstOrDefault(device => device.VendorId == vendorId && device.ProductId == productId);

    /// <summary>Validated: the features tested on this very link; every other one is read-only.</summary>
    private static KnownDevice WlMouse(ushort productId, string name, string connection, IReadOnlySet<DeviceFeature>? validated = null) =>
        new(WlMouseVendorId, productId, name, DeviceKind.Mouse, connection, WlMouseFeatures(connection != WiredConnection, validated ?? new HashSet<DeviceFeature>()));

    // Same CompX protocol per the WLMOUSE Hub model list and OpenMouse; a model without a setting answers "unsupported".
    private static IReadOnlyList<FeatureSupport> WlMouseFeatures(bool isReceiver, IReadOnlySet<DeviceFeature> validated) =>
    [
        .. WlMouseSettings.Concat(isReceiver ? WlMouseReceiverSettings : [])
            .Select(feature => new FeatureSupport(feature, validated.Contains(feature) ? FeatureState.Editable : FeatureState.NotValidated)),

        // Page 04 writes macro flash (docs/protocols/wlmouse.md section 5).
        new(DeviceFeature.Macros, FeatureState.Blocked),
    ];
}
