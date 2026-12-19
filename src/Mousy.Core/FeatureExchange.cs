namespace Mousy.Core;

/// <summary>
/// Feature-report exchanges on a HID collection opened with zero access rights, so its input reports can never be read.
/// Every report starts with its report ID.
/// </summary>
public interface IFeatureExchange : IDisposable
{
    /// <summary>
    /// Sends the report, waits replyDelay, then returns the reply report, holding the collection's shared lock throughout.
    /// Null when another program kept the lock past the timeout.
    /// </summary>
    Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, TimeSpan replyDelay, CancellationToken cancellationToken);
}

/// <summary>The read-only chokepoint: a report the policy does not classify as a read never reaches the device.</summary>
internal sealed class ReadOnlyFeatureExchange(IFeatureExchange inner, ICommandPolicy policy) : IFeatureExchange
{
    public Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, TimeSpan replyDelay, CancellationToken cancellationToken)
    {
        if (policy.Classify(report.Span) != CommandKind.Read)
        {
            throw new CommandRejectedException($"Command {Convert.ToHexString(report.Span[..Math.Min(9, report.Length)])} is not in the read-only allowlist.");
        }

        return inner.ExchangeAsync(report, replyDelay, cancellationToken);
    }

    public void Dispose() => inner.Dispose();
}
