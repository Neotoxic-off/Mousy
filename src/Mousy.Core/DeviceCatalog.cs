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
    /// WLMOUSE: only the Beast Miao, validated by the user on hardware; the other WLMOUSE ids wait for proof in
    /// docs/protocols/wlmouse.md section 8.
    /// Left out: Beast X 4K (report 4 with CRC-16, another protocol) and other brands on the same framing (other command sets).
    /// </summary>
    public static IReadOnlyList<KnownDevice> All { get; } =
    [
        new(EndgameGearVendorId, 0x5025, "Endgame Gear KB65HE", DeviceKind.Keyboard, WiredConnection, Kb65He),
        new(EndgameGearVendorId, 0x5026, "Endgame Gear KB65HE", DeviceKind.Keyboard, WiredConnection, Kb65He),

        WlMouse(0xA866, "WLMOUSE Beast Miao", "8K receiver", BeastMiaoValidated),
        WlMouse(0xA867, "WLMOUSE Beast Miao", WiredConnection, BeastMiaoValidated),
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
