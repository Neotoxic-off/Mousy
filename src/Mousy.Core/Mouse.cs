using System.Text;

namespace Mousy.Core;

/// <summary>Percent is null when the device reports an unknown level.</summary>
public sealed record BatteryStatus(int? Percent, bool IsCharging);

public readonly record struct DpiStage(int X, int Y);

/// <summary>What the device accepts; drivers reject any other value instead of clamping it.</summary>
public sealed record MouseLimits(int MinDpi, int MaxDpi, int DpiStep, IReadOnlyList<int> PollingRatesHz)
{
    // Lists compare by content, so two reads of the same mouse are equal.
    public bool Equals(MouseLimits? other) =>
        other is not null
        && MinDpi == other.MinDpi
        && MaxDpi == other.MaxDpi
        && DpiStep == other.DpiStep
        && PollingRatesHz.SequenceEqual(other.PollingRatesHz);

    public override int GetHashCode() => HashCode.Combine(MinDpi, MaxDpi, DpiStep, PollingRatesHz.Count);
}

/// <summary>
/// One setting the device reported, with the only values the driver writes for it. Units: lift-off distance in tenths
/// of a millimetre, debounce in ms, angle tuning in degrees, sleep timeout in seconds (0 = never), on/off settings 0 or 1,
/// receiver default screen 1 = mouse stats, 2 = USB monitor, 3 = media.
/// </summary>
public sealed record SettingStatus(DeviceFeature Feature, int Value, IReadOnlyList<int> Choices)
{
    public bool Equals(SettingStatus? other) =>
        other is not null && Feature == other.Feature && Value == other.Value && Choices.SequenceEqual(other.Choices);

    public override int GetHashCode() => HashCode.Combine(Feature, Value, Choices.Count);
}

/// <summary>
/// Onboard profiles. Active is 1-based. Names holds one name per profile, or nothing when the mouse does not report
/// names; a name takes 1 to MaxNameBytes bytes in UTF-8 and in UTF-16 (a mouse may store either, see StoredByteCount).
/// </summary>
public sealed record ProfileStatus(int Active, int Count, IReadOnlyList<string> Names, int MaxNameBytes)
{
    public bool AcceptsName(string name) => !string.IsNullOrEmpty(name) && StoredByteCount(name) <= MaxNameBytes;

    /// <summary>The bytes the name takes in the wider of UTF-8 and UTF-16, so it fits whichever the mouse keeps.</summary>
    public static int StoredByteCount(string name) => Math.Max(Encoding.UTF8.GetByteCount(name), Encoding.Unicode.GetByteCount(name));

    public bool Equals(ProfileStatus? other) =>
        other is not null
        && Active == other.Active
        && Count == other.Count
        && Names.SequenceEqual(other.Names)
        && MaxNameBytes == other.MaxNameBytes;

    public override int GetHashCode() => HashCode.Combine(Active, Count, Names.Count, MaxNameBytes);
}

/// <summary>
/// Settings holds only what the mouse answered; a model without a feature leaves it out. Profiles is null and Buttons
/// empty when the mouse does not report them.
/// </summary>
public sealed record MouseStatus(
    string? Firmware,
    BatteryStatus Battery,
    IReadOnlyList<DpiStage> DpiStages,
    int ActiveDpiStage,
    int PollingRateHz,
    MouseLimits Limits,
    IReadOnlyList<SettingStatus> Settings)
{
    public ProfileStatus? Profiles { get; init; }

    /// <summary>What each button does, for the buttons the mouse answered.</summary>
    public IReadOnlyList<ButtonBinding> Buttons { get; init; } = [];

    // Lists compare by content, so the app can tell whether a new read changed anything.
    public bool Equals(MouseStatus? other) =>
        other is not null
        && Firmware == other.Firmware
        && Battery == other.Battery
        && DpiStages.SequenceEqual(other.DpiStages)
        && ActiveDpiStage == other.ActiveDpiStage
        && PollingRateHz == other.PollingRateHz
        && Limits == other.Limits
        && Settings.SequenceEqual(other.Settings)
        && Profiles == other.Profiles
        && Buttons.SequenceEqual(other.Buttons);

    public override int GetHashCode() => HashCode.Combine(
        HashCode.Combine(Firmware, Battery, DpiStages.Count, ActiveDpiStage, PollingRateHz, Limits, Settings.Count), Profiles, Buttons.Count);
}

/// <summary>
/// The wireless receiver itself; it answers while the mouse sleeps. PairedProductId is the USB product id of the mouse
/// it is paired with, null when it does not say. Settings holds only what the receiver answered (its screen, if any).
/// </summary>
public sealed record ReceiverStatus(string? Firmware, ushort? PairedProductId, IReadOnlyList<SettingStatus> Settings)
{
    public bool Equals(ReceiverStatus? other) =>
        other is not null
        && Firmware == other.Firmware
        && PairedProductId == other.PairedProductId
        && Settings.SequenceEqual(other.Settings);

    public override int GetHashCode() => HashCode.Combine(Firmware, PairedProductId, Settings.Count);
}

/// <summary>One mouse protocol. New brands add an implementation, never a switch on the vendor.</summary>
public interface IMouseDriver : IDisposable
{
    /// <summary>
    /// Null when the mouse does not answer (a wireless mouse asleep or out of range). It throws
    /// DeviceNotRespondingException only if the mouse stops answering in the middle of the read.
    /// </summary>
    Task<MouseStatus?> ReadStatusAsync(CancellationToken cancellationToken);

    /// <summary>Null for a wired mouse.</summary>
    Task<ReceiverStatus?> ReadReceiverAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes one setting of the mouse or of its receiver, then reads it back. Rejects a feature the device did not
    /// report and any value outside its choices. Writes nothing when it is already set.
    /// </summary>
    Task SetSettingAsync(DeviceFeature feature, int value, CancellationToken cancellationToken);

    /// <summary>Sets both axes of every stage; the stage count stays the same. Writes nothing when already set.</summary>
    Task SetDpiStagesAsync(IReadOnlyList<int> dpiPerStage, CancellationToken cancellationToken);

    /// <summary>Writes nothing when the rate is already set.</summary>
    Task SetPollingRateAsync(int hertz, CancellationToken cancellationToken);

    /// <summary>Switches the mouse to a stage (0-based), like its DPI button. Writes nothing when it is already active.</summary>
    Task SetActiveDpiStageAsync(int stageIndex, CancellationToken cancellationToken);

    /// <summary>Switches the mouse to an onboard profile (1-based, up to its profile count). Writes nothing when it is already active.</summary>
    Task SetActiveProfileAsync(int profile, CancellationToken cancellationToken);

    /// <summary>Renames the active profile (see ProfileStatus.AcceptsName). Writes nothing when it already has that name.</summary>
    Task SetProfileNameAsync(string name, CancellationToken cancellationToken);

    /// <summary>Assigns an action to a button of the active profile. Writes nothing when the button already does it.</summary>
    Task SetButtonActionAsync(MouseButton button, ButtonAction action, CancellationToken cancellationToken);
}
