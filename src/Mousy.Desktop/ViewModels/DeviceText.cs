using System.Globalization;
using Mousy.Core;
using Mousy.Desktop.Devices;

namespace Mousy.Desktop.ViewModels;

/// <summary>Every user-facing string about devices and features, so the card, the page and the widget agree.</summary>
internal static class DeviceText
{
    /// <summary>Polling chip label: "1K" style from 1000 Hz up.</summary>
    public static string PollingLabelOf(int hertz) => hertz >= 1000
        ? string.Format(CultureInfo.InvariantCulture, "{0}K", hertz / 1000)
        : hertz.ToString(CultureInfo.InvariantCulture);

    // Segoe Fluent Icons.
    public const string MouseGlyph = "\uE962";
    public const string KeyboardGlyph = "\uE92E";

    // Segoe Fluent Icons "USB".
    public const string ReceiverGlyph = "\uE88E";

    /// <summary>The reason of an Editable feature shown without its control.</summary>
    public const string NotReadReason = "Mousy can change it, but the device did not report it on the last read (asleep or out of range?).";

    private const string ReceiverSection = "Receiver screen";
    private const int SecondsPerMinute = 60;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    // Page layout: each section's title and its features, in display order. A new feature gets a line here.
    private static readonly Dictionary<DeviceFeature, (string Section, int Order)> Layout = LayoutOf(
    [
        ("Performance", [DeviceFeature.Profiles, DeviceFeature.DpiStages, DeviceFeature.PollingRate]),
        ("Sensor", [
            DeviceFeature.LiftOffDistance, DeviceFeature.Debounce, DeviceFeature.MotionSync, DeviceFeature.AngleSnapping,
            DeviceFeature.RippleControl, DeviceFeature.HyperMode, DeviceFeature.TurboMode, DeviceFeature.AngleTuning,
        ]),
        ("Buttons", [DeviceFeature.ButtonRemap, DeviceFeature.ButtonCombinations, DeviceFeature.Macros]),
        ("Power", [DeviceFeature.SleepTimeout]),
        (ReceiverSection, [DeviceFeature.ReceiverScreen, DeviceFeature.ReceiverDefaultScreen, DeviceFeature.ReceiverDoubleTap]),
        ("Actuation & rapid trigger", [DeviceFeature.ActuationPoint, DeviceFeature.RapidTrigger]),
        ("Keys", [DeviceFeature.Socd, DeviceFeature.DynamicKeystroke, DeviceFeature.KeyRemap]),
        ("Lighting", [DeviceFeature.Lighting]),
    ]);

    public static string KindOf(DeviceKind kind) => kind == DeviceKind.Mouse ? "Mouse" : "Keyboard";

    public static string GlyphOf(DeviceKind kind) => kind == DeviceKind.Mouse ? MouseGlyph : KeyboardGlyph;

    public static string StatusOf(DeviceSupport support, string id) => support switch
    {
        DeviceSupport.Supported => "Supported",
        DeviceSupport.ReadOnly => "Read-only: writes not validated yet",
        _ => $"Detected, not supported ({id})",
    };

    // Without a protocol read, the USB revision is the only version Windows can give.
    public static string FirmwareOf(DeviceSnapshot snapshot) => (snapshot.Mouse?.Firmware, snapshot.Receiver?.Firmware) switch
    {
        ({ } mouse, { } receiver) => $"Mouse firmware {mouse} · receiver {receiver}",
        ({ } mouse, null) => $"Mouse firmware {mouse}",
        (null, { } receiver) => $"Receiver firmware {receiver}",
        _ => $"USB revision {snapshot.Device.UsbRevision}",
    };

    public static string ReceiverFirmwareOf(ReceiverStatus receiver) =>
        receiver.Firmware is { } firmware ? $"Firmware {firmware}" : "Firmware unknown";

    /// <summary>The mouse the receiver is paired with: its catalog name, else its USB id.</summary>
    public static string PairedMouseOf(DeviceSnapshot snapshot) => snapshot.Receiver?.PairedProductId switch
    {
        { } productId => DeviceCatalog.Find(snapshot.Device.VendorId, productId)?.Name
            ?? string.Format(Invariant, "{0:X4}:{1:X4}", snapshot.Device.VendorId, productId),
        null => "Unknown",
    };

    /// <summary>Whether the mouse answered through its receiver on the last read.</summary>
    public static string MouseLinkOf(DeviceSnapshot snapshot) => snapshot switch
    {
        { IsMouseOnCable: true } => "Connected by cable",
        { IsMouseAsleep: true } => "Asleep or out of range",
        { Mouse: null } => "Unknown",
        _ => "Connected",
    };

    /// <summary>A setting value in its unit (see SettingStatus). Debounce is a bare number: its sixteen buttons must stay narrow.</summary>
    public static string SettingValueOf(DeviceFeature feature, int value) => feature switch
    {
        DeviceFeature.LiftOffDistance => string.Format(Invariant, "{0:0.0} mm", value / 10.0),
        DeviceFeature.AngleTuning => string.Format(Invariant, "{0:+0;-0;0}°", value),
        DeviceFeature.SleepTimeout => SleepTimeoutOf(value),
        DeviceFeature.ReceiverDefaultScreen => value switch
        {
            1 => "Mouse stats",
            2 => "USB monitor",
            3 => "Media",
            _ => value.ToString(Invariant),
        },
        _ => value.ToString(Invariant),
    };

    public static string BatteryOf(BatteryStatus battery)
    {
        string text = battery.Percent is { } percent
            ? string.Format(Invariant, "Battery {0}%", percent)
            : "Battery unknown";
        return battery.IsCharging ? text + " (charging)" : text;
    }

    public static string MouseSummaryOf(MouseStatus mouse)
    {
        // A mouse whose DPI and polling are write-only (SteelSeries) reports no stage.
        if (mouse.DpiStages.Count == 0)
        {
            return BatteryOf(mouse.Battery);
        }

        DpiStage stage = mouse.DpiStages[mouse.ActiveDpiStage];
        string dpi = stage.X == stage.Y
            ? string.Format(Invariant, "{0} DPI", stage.X)
            : string.Format(Invariant, "{0}×{1} DPI", stage.X, stage.Y);
        return string.Format(Invariant, "{0} · {1} · {2} Hz", BatteryOf(mouse.Battery), dpi, mouse.PollingRateHz);
    }

    public static string SettingsSummaryOf(MouseStatus mouse)
    {
        if (mouse.DpiStages.Count == 0)
        {
            return "DPI and polling not readable";
        }

        DpiStage stage = mouse.DpiStages[mouse.ActiveDpiStage];
        return string.Format(Invariant, "{0} DPI · {1} Hz", stage.X, mouse.PollingRateHz);
    }

    public static string NameOf(DeviceFeature feature) => feature switch
    {
        DeviceFeature.DpiStages => "DPI stages",
        DeviceFeature.PollingRate => "Polling rate",
        DeviceFeature.LiftOffDistance => "Lift-off distance",
        DeviceFeature.Debounce => "Debounce time",
        DeviceFeature.MotionSync => "Motion sync",
        DeviceFeature.AngleSnapping => "Angle snapping",
        DeviceFeature.RippleControl => "Ripple control",
        DeviceFeature.HyperMode => "Hyper mode",
        DeviceFeature.TurboMode => "Turbo mode (20K FPS)",
        DeviceFeature.AngleTuning => "Angle tuning",
        DeviceFeature.SleepTimeout => "Sleep timeout",
        DeviceFeature.ButtonCombinations => "Button combinations",
        DeviceFeature.ReceiverScreen => "Receiver screen",
        DeviceFeature.ReceiverDefaultScreen => "Default screen",
        DeviceFeature.ReceiverDoubleTap => "Touch double-tap",
        DeviceFeature.ButtonRemap => "Button remap",
        DeviceFeature.Macros => "Macros",
        DeviceFeature.ActuationPoint => "Actuation point",
        DeviceFeature.RapidTrigger => "Rapid trigger",
        DeviceFeature.Socd => "SOCD (snap tap)",
        DeviceFeature.DynamicKeystroke => "Dynamic keystroke (DKS)",
        DeviceFeature.KeyRemap => "Key remap",
        DeviceFeature.Lighting => "Lighting",
        DeviceFeature.Profiles => "Onboard profiles",
        _ => throw new ArgumentOutOfRangeException(nameof(feature), feature, "Feature has no display name."),
    };

    /// <summary>One line under a setting's name; empty when the name says enough.</summary>
    public static string DescriptionOf(DeviceFeature feature) => feature switch
    {
        DeviceFeature.PollingRate => "Reports sent to the PC each second, in Hz.",
        DeviceFeature.LiftOffDistance => "Height at which the sensor stops tracking.",
        DeviceFeature.Debounce => "Delay before a click counts, in milliseconds.",
        DeviceFeature.MotionSync => "Times sensor reads with the polling rate.",
        DeviceFeature.AngleSnapping => "Straightens lines drawn by hand.",
        DeviceFeature.TurboMode => "Needs hyper mode on.",
        DeviceFeature.AngleTuning => "Rotates the sensor's axes.",
        DeviceFeature.SleepTimeout => "Idle time before the mouse sleeps.",
        _ => string.Empty,
    };

    public static string SectionOf(DeviceFeature feature) =>
        Layout.TryGetValue(feature, out (string Section, int Order) place)
            ? place.Section
            : throw new ArgumentOutOfRangeException(nameof(feature), feature, "Feature has no section.");

    /// <summary>The feature's place on a page: sections in order, then rows in order within a section.</summary>
    public static int OrderOf(DeviceFeature feature) =>
        Layout.TryGetValue(feature, out (string Section, int Order) place)
            ? place.Order
            : throw new ArgumentOutOfRangeException(nameof(feature), feature, "Feature has no section.");

    public static string StateOf(FeatureState state) => state switch
    {
        FeatureState.Editable => "Editable",
        FeatureState.NotValidated => "Not validated",
        FeatureState.ProtocolUnknown => "Protocol not decoded",
        FeatureState.Blocked => "Blocked",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "State has no label."),
    };

    public static string ReasonOf(FeatureState state) => state switch
    {
        FeatureState.Editable => "Read and written by Mousy, checked on real hardware.",
        FeatureState.NotValidated => "Protocol known, not tested on this device yet: Mousy does not change it.",
        FeatureState.ProtocolUnknown => "The vendor protocol is not decoded yet: Mousy cannot read or change it.",
        FeatureState.Blocked => "Writes the device's permanent memory with no known recovery: never sent.",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, "State has no reason."),
    };

    public static bool IsReceiverFeature(DeviceFeature feature) => SectionOf(feature) == ReceiverSection;

    /// <summary>"Editable" features need no explanation; the others say why Mousy does not change them.</summary>
    public static string ReadOnlyReasonOf(FeatureState state) => $"{StateOf(state)}: {ReasonOf(state)}";

    /// <summary>The profile's name, or "Profile n" when the mouse gives none.</summary>
    public static string ProfileNameOf(ProfileStatus profiles, int number) =>
        profiles.Names.Count >= number && profiles.Names[number - 1].Length > 0
            ? profiles.Names[number - 1]
            : string.Format(Invariant, "Profile {0}", number);

    public static string ButtonNameOf(MouseButton button) => button switch
    {
        MouseButton.Left => "Left button",
        MouseButton.Right => "Right button",
        MouseButton.Middle => "Middle button",
        MouseButton.Back => "Back (side)",
        MouseButton.Forward => "Forward (side)",
        _ => throw new ArgumentOutOfRangeException(nameof(button), button, "Button has no display name."),
    };

    /// <summary>An action the menu does not list, as the mouse reported it.</summary>
    public static string UnlistedActionOf(ButtonAction action) => action.Kind switch
    {
        ButtonActionKind.Keyboard => string.Format(Invariant, "Key: HID 0x{0:X2}, modifiers 0x{1:X2}", action.Code, action.Modifiers),
        ButtonActionKind.Consumer => string.Format(Invariant, "Media: HID 0x{0:X4}", action.Code),
        _ => string.Format(Invariant, "Macro or other action (type 0x{0:X2}): not changed here", action.Code),
    };

    private static Dictionary<DeviceFeature, (string Section, int Order)> LayoutOf((string Section, DeviceFeature[] Features)[] sections) =>
        sections
            .SelectMany(section => section.Features.Select(feature => (section.Section, Feature: feature)))
            .Select((place, order) => (place.Feature, place.Section, Order: order))
            .ToDictionary(place => place.Feature, place => (place.Section, place.Order));

    private static string SleepTimeoutOf(int seconds) => seconds switch
    {
        0 => "Never",
        _ when seconds % SecondsPerMinute == 0 => string.Format(Invariant, "{0} min", seconds / SecondsPerMinute),
        _ => string.Format(Invariant, "{0} s", seconds),
    };
}
