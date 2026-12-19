namespace Mousy.Core.Automation;

/// <summary>
/// Decides when to warn that a mouse battery is low: once per discharge, per device. A device that charges, or that
/// reports more than the threshold again, can be warned about on its next discharge.
/// </summary>
public sealed class LowBatteryAlerts
{
    public const int ThresholdPercent = 20;

    private readonly HashSet<string> _alerted = new(StringComparer.Ordinal);

    /// <summary>True the first time a discharging device reports the threshold or less; a null percent changes nothing.</summary>
    public bool ShouldAlert(string deviceId, int? percent, bool isCharging)
    {
        ArgumentNullException.ThrowIfNull(deviceId);
        if (isCharging || percent > ThresholdPercent)
        {
            _ = _alerted.Remove(deviceId);
            return false;
        }

        return percent is not null && _alerted.Add(deviceId);
    }
}
