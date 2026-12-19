using Mousy.Core;

namespace Mousy.Core.Tests;

public sealed class MouseStatusTests
{
    private static readonly MouseStatus Read = NewRead();

    public static TheoryData<MouseStatus> OneValueChanged =>
    [
        NewRead() with { Battery = new BatteryStatus(79, false) },
        NewRead() with { DpiStages = [new DpiStage(400, 400), new DpiStage(1600, 1600)] },
        NewRead() with { DpiStages = [new DpiStage(400, 400)] },
        NewRead() with { ActiveDpiStage = 0 },
        NewRead() with { Limits = new MouseLimits(50, 26000, 50, [1000, 2000, 4000]) },
        NewRead() with { Settings = [new SettingStatus(DeviceFeature.MotionSync, 0, [0, 1])] },
        NewRead() with { Settings = [new SettingStatus(DeviceFeature.MotionSync, 1, [0, 1, 2])] },
        NewRead() with { Settings = [] },
        NewRead() with { Profiles = new ProfileStatus(2, 3, ["Work", "Game", "Office"], 56) },
        NewRead() with { Profiles = new ProfileStatus(1, 3, ["Work", "Game", "Desk"], 56) },
        NewRead() with { Profiles = null },
        NewRead() with { Buttons = [new ButtonBinding(MouseButton.Back, new ButtonAction(ButtonActionKind.DpiUp))] },
        NewRead() with { Buttons = [] },
    ];

    [Theory]
    [InlineData(0, "", false)]
    [InlineData(0, "a", true)]
    [InlineData(28, "", true)]
    [InlineData(28, "a", false)]
    [InlineData(0, "abcdefghijklmnopqrstuvwxyzab", true)]
    [InlineData(0, "abcdefghijklmnopqrstuvwxyzabc", false)]
    public void ProfileStatus_AcceptsName_OneTo56BytesInUtf8AndUtf16(int twoByteLetters, string tail, bool accepted)
    {
        string name = new string('é', twoByteLetters) + tail;

        new ProfileStatus(1, 1, [], 56).AcceptsName(name).Should().Be(accepted);
    }

    [Fact]
    public void Equals_TwoReadsWithSameValuesInNewLists_AreEqualWithSameHash()
    {
        MouseStatus again = NewRead();

        again.Should().Be(Read);
        again.GetHashCode().Should().Be(Read.GetHashCode());
    }

    [Theory]
    [MemberData(nameof(OneValueChanged))]
    public void Equals_OneValueChanged_IsNotEqual(MouseStatus changed)
    {
        changed.Should().NotBe(Read);
    }

    private static MouseStatus NewRead() => new(
        "1.0.3",
        new BatteryStatus(80, false),
        [new DpiStage(400, 400), new DpiStage(800, 800)],
        1,
        1000,
        new MouseLimits(50, 26000, 50, [1000, 2000, 4000, 8000]),
        [new SettingStatus(DeviceFeature.MotionSync, 1, [0, 1])])
    {
        Profiles = new ProfileStatus(1, 3, ["Work", "Game", "Office"], 56),
        Buttons = [new ButtonBinding(MouseButton.Back, new ButtonAction(ButtonActionKind.MouseButton, (int)MouseButton.Back))],
    };
}
