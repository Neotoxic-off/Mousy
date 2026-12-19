namespace Mousy.Core;

/// <summary>
/// Output and input reports on the vendor-defined collections of one device interface (Logitech HID++). Every report
/// starts with its report ID. One exchange at a time.
/// </summary>
public interface IHidReportTransport : IDisposable
{
    /// <summary>
    /// Discards queued input, writes the output report to the collection whose output length equals its length, then
    /// returns the first input report isReply accepts, from any collection, skipping the others. Null when no such report
    /// came within the timeout.
    /// </summary>
    Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, Func<byte[], bool> isReply, TimeSpan timeout, CancellationToken cancellationToken);
}

/// <summary>
/// The chokepoint every outgoing report of a read-only report protocol goes through: only reads reach the device;
/// writes, forbidden and unknown commands are refused before they are sent.
/// </summary>
public sealed class GuardedReportTransport(IHidReportTransport inner, ICommandPolicy policy) : IHidReportTransport
{
    public Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, Func<byte[], bool> isReply, TimeSpan timeout, CancellationToken cancellationToken)
    {
        if (policy.Classify(report.Span) != CommandKind.Read)
        {
            throw new CommandRejectedException($"Command {Convert.ToHexString(report.Span[..Math.Min(8, report.Length)])} is not an allowed read.");
        }

        return inner.ExchangeAsync(report, isReply, timeout, cancellationToken);
    }

    public void Dispose() => inner.Dispose();
}
