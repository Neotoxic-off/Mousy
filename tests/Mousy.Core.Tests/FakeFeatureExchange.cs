using System.Collections.ObjectModel;
using Mousy.Core;

namespace Mousy.Core.Tests;

/// <summary>
/// Records sent reports and reply waits; answers from a queue, where null means another program held the lock.
/// An empty queue answers zeros, which is no answer.
/// </summary>
public sealed class FakeFeatureExchange : IFeatureExchange
{
    private const int ZeroReplyLength = 91;
    private readonly Queue<byte[]?> _replies = new();

    public Collection<byte[]> Sent { get; } = [];

    public Collection<TimeSpan> Waits { get; } = [];

    public void Reply(params byte[]?[] replies)
    {
        ArgumentNullException.ThrowIfNull(replies);
        foreach (byte[]? reply in replies)
        {
            _replies.Enqueue(reply);
        }
    }

    public Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, TimeSpan replyDelay, CancellationToken cancellationToken)
    {
        Sent.Add(report.ToArray());
        Waits.Add(replyDelay);
        return Task.FromResult(_replies.Count > 0 ? _replies.Dequeue() : new byte[ZeroReplyLength]);
    }

    public void Dispose()
    {
    }
}
