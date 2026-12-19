using Mousy.Core.Automation;

namespace Mousy.Core.Tests;

public sealed class AutomationLowBatteryAlertsTests
{
    private const string Mouse = "36A7:A887";
    private const string OtherMouse = "36A7:A888";

    private readonly LowBatteryAlerts _alerts = new();

    [Theory]
    [InlineData(20, false, true)]
    [InlineData(0, false, true)]
    [InlineData(21, false, false)]
    [InlineData(null, false, false)]
    [InlineData(5, true, false)]
    public void ShouldAlert_FirstReport_AlertsOnlyAtOrBelowThresholdWhileDischarging(int? percent, bool isCharging, bool expected)
    {
        bool alert = _alerts.ShouldAlert(Mouse, percent, isCharging);

        alert.Should().Be(expected);
    }

    [Fact]
    public void ShouldAlert_StillDischarging_AlertsOncePerDischarge()
    {
        _ = _alerts.ShouldAlert(Mouse, 20, isCharging: false);

        bool again = _alerts.ShouldAlert(Mouse, 18, isCharging: false);

        again.Should().BeFalse();
    }

    [Fact]
    public void ShouldAlert_AfterCharging_AlertsOnNextDischarge()
    {
        _ = _alerts.ShouldAlert(Mouse, 20, isCharging: false);
        _ = _alerts.ShouldAlert(Mouse, 15, isCharging: true);

        bool next = _alerts.ShouldAlert(Mouse, 15, isCharging: false);

        next.Should().BeTrue();
    }

    [Fact]
    public void ShouldAlert_AfterGoingAboveThreshold_AlertsOnNextDischarge()
    {
        _ = _alerts.ShouldAlert(Mouse, 20, isCharging: false);
        _ = _alerts.ShouldAlert(Mouse, 21, isCharging: false);

        bool next = _alerts.ShouldAlert(Mouse, 19, isCharging: false);

        next.Should().BeTrue();
    }

    [Fact]
    public void ShouldAlert_UnknownPercentBetweenLowReports_KeepsTheDischarge()
    {
        _ = _alerts.ShouldAlert(Mouse, 20, isCharging: false);
        _ = _alerts.ShouldAlert(Mouse, null, isCharging: false);

        bool again = _alerts.ShouldAlert(Mouse, 19, isCharging: false);

        again.Should().BeFalse();
    }

    [Fact]
    public void ShouldAlert_OtherDevice_HasItsOwnState()
    {
        _ = _alerts.ShouldAlert(Mouse, 10, isCharging: false);

        bool other = _alerts.ShouldAlert(OtherMouse, 10, isCharging: false);

        other.Should().BeTrue();
    }
}
