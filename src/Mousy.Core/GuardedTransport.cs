namespace Mousy.Core;

/// <summary>
/// The single chokepoint every outgoing report goes through. Forbidden or unknown commands never
/// reach the device, and writes are refused on devices not validated on real hardware.
/// </summary>
public sealed class GuardedTransport(IHidTransport inner, ICommandPolicy policy, bool writesEnabled) : IHidTransport
{
    public Task SetFeatureAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken)
    {
        EnsureAllowed(report.Span);
        return inner.SetFeatureAsync(report, cancellationToken);
    }

    public Task<byte[]> GetFeatureAsync(byte reportId, CancellationToken cancellationToken) =>
        inner.GetFeatureAsync(reportId, cancellationToken);

    public void Dispose() => inner.Dispose();

    private void EnsureAllowed(ReadOnlySpan<byte> report)
    {
        CommandKind kind = policy.Classify(report);
        if (kind == CommandKind.Forbidden)
        {
            throw new CommandRejectedException($"Command {Convert.ToHexString(report[..Math.Min(8, report.Length)])} is not in the device allowlist.");
        }

        if (kind == CommandKind.Write && !writesEnabled)
        {
            throw new CommandRejectedException("Writes are disabled: this device has not been validated on real hardware.");
        }
    }
}
