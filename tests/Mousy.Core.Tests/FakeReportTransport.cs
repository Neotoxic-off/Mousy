using System.Collections.ObjectModel;
using Mousy.Core;

namespace Mousy.Core.Tests;

/// <summary>A device as a table: each request (hex) gets its input reports; an unknown request times out (null).</summary>
public sealed class FakeReportTransport : IHidReportTransport
{
    private readonly Dictionary<string, byte[][]> _answers = [];

    public Collection<byte[]> Sent { get; } = [];

    /// <summary>The input reports that follow this request, in order; the exchange returns the first the matcher accepts.</summary>
    public void Answer(string requestHex, params string[] reportsHex)
    {
        ArgumentNullException.ThrowIfNull(reportsHex);
        _answers[requestHex] = [.. reportsHex.Select(Convert.FromHexString)];
    }

    public Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, Func<byte[], bool> isReply, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isReply);
        Sent.Add(report.ToArray());
        byte[][] reports = _answers.GetValueOrDefault(Convert.ToHexString(report.Span), []);
        return Task.FromResult<byte[]?>(reports.FirstOrDefault(isReply));
    }

    public void Dispose()
    {
    }
}
