using Mousy.Core;

namespace Mousy.Core.Tests;

public sealed class SettingControlsTests
{
    public static TheoryData<DeviceFeature, int[], SettingControl> Controls => new()
    {
        { DeviceFeature.MotionSync, [0, 1], SettingControl.Toggle },
        { DeviceFeature.LiftOffDistance, [0, 1], SettingControl.Toggle },
        { DeviceFeature.LiftOffDistance, [7, 10, 20], SettingControl.Slider },
        { DeviceFeature.SleepTimeout, [30, 60, 120, 300, 600, 1800, 0], SettingControl.Slider },
        { DeviceFeature.AngleTuning, [.. Enumerable.Range(-30, 61)], SettingControl.Slider },
        { DeviceFeature.Debounce, [.. Enumerable.Range(0, 16)], SettingControl.Segmented },
        { DeviceFeature.Debounce, [.. Enumerable.Range(0, 17)], SettingControl.Slider },
        { DeviceFeature.ReceiverDefaultScreen, [1, 2, 3], SettingControl.Segmented },
        { DeviceFeature.MotionSync, [1, 0], SettingControl.Segmented },
        { DeviceFeature.LiftOffDistance, [7], SettingControl.Segmented },
        { DeviceFeature.LiftOffDistance, [], SettingControl.Segmented },
    };

    public static TheoryData<int[], int, int> Nearest => new()
    {
        { [7, 10, 20], 10, 1 },
        { [7, 10, 20], 14, 1 },
        { [7, 10, 20], 16, 2 },
        { [10, 20], 15, 0 },
        { [7, 10, 20], 0, 0 },
        { [7, 10, 20], int.MaxValue, 2 },
        { [30, 60, 0], int.MinValue, 2 },
        { [], 5, -1 },
    };

    [Theory]
    [MemberData(nameof(Controls))]
    public void For_PicksTheControlFromTheChoices(DeviceFeature feature, int[] choices, SettingControl expected)
    {
        SettingControls.For(feature, choices).Should().Be(expected);
    }

    [Theory]
    [MemberData(nameof(Nearest))]
    public void IndexNearest_ReturnsTheValueOrTheNearestChoice(int[] choices, int value, int expected)
    {
        SettingControls.IndexNearest(choices, value).Should().Be(expected);
    }
}
