namespace Mousy.Core;

/// <summary>A setting a keyboard or mouse has in hardware, whether or not the app can change it yet.</summary>
public enum DeviceFeature
{
    DpiStages,
    PollingRate,
    LiftOffDistance,
    Debounce,
    MotionSync,
    AngleSnapping,
    RippleControl,
    HyperMode,
    TurboMode,
    AngleTuning,
    SleepTimeout,
    ButtonCombinations,
    ReceiverScreen,
    ReceiverDefaultScreen,
    ReceiverDoubleTap,
    ButtonRemap,
    Macros,
    ActuationPoint,
    RapidTrigger,
    Socd,
    DynamicKeystroke,
    KeyRemap,
    Lighting,

    /// <summary>Onboard profiles: switch the active one, rename it.</summary>
    Profiles,
}

public enum FeatureState
{
    /// <summary>Validated on real hardware: the app reads and writes it.</summary>
    Editable,

    /// <summary>Protocol documented but not validated on real hardware: the app never writes it.</summary>
    NotValidated,

    /// <summary>The device has it, but its protocol is not decoded yet.</summary>
    ProtocolUnknown,

    /// <summary>Writes permanent memory with no known recovery path: never sent.</summary>
    Blocked,
}

public readonly record struct FeatureSupport(DeviceFeature Feature, FeatureState State);
