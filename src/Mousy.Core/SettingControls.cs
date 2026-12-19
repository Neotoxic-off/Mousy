namespace Mousy.Core;

/// <summary>The control a setting is edited with.</summary>
public enum SettingControl
{
    /// <summary>Two choices, 0 and 1: a switch.</summary>
    Toggle,

    /// <summary>A few choices side by side, the chosen one filled.</summary>
    Segmented,

    /// <summary>A slider over the choices, in their order.</summary>
    Slider,
}

/// <summary>Picks the control of a setting from its choices, and places a value among them.</summary>
public static class SettingControls
{
    /// <summary>More choices than this get a slider: a row of buttons would no longer fit.</summary>
    public const int MaxSegments = 16;

    // Read as a scale (a height, an angle, a delay): a slider even with few choices.
    private static readonly HashSet<DeviceFeature> Scales = [DeviceFeature.LiftOffDistance, DeviceFeature.AngleTuning, DeviceFeature.SleepTimeout];

    public static SettingControl For(DeviceFeature feature, IReadOnlyList<int> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        if (choices is [0, 1])
        {
            return SettingControl.Toggle;
        }

        return choices.Count > 1 && (Scales.Contains(feature) || choices.Count > MaxSegments) ? SettingControl.Slider : SettingControl.Segmented;
    }

    /// <summary>The index of the value, else of the choice nearest to it (the first one on a tie); -1 without choices.</summary>
    public static int IndexNearest(IReadOnlyList<int> choices, int value)
    {
        ArgumentNullException.ThrowIfNull(choices);
        int nearest = -1;
        for (int index = 0; index < choices.Count; index++)
        {
            if (nearest < 0 || Distance(choices[index], value) < Distance(choices[nearest], value))
            {
                nearest = index;
            }
        }

        return nearest;
    }

    private static long Distance(int choice, int value) => Math.Abs((long)choice - value);
}
