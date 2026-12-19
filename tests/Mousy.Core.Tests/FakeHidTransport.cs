using System.Collections.ObjectModel;
using Mousy.Core;

namespace Mousy.Core.Tests;

/// <summary>Records sent reports and answers GetFeature from a queue (an empty queue answers zeros).</summary>
public sealed class FakeHidTransport : IHidTransport
{
    private const int ZeroReplyLength = 65;
    private readonly Queue<byte[]> _replies = new();

    public Collection<byte[]> Sent { get; } = [];

    public void Reply(params byte[][] replies)
    {
        ArgumentNullException.ThrowIfNull(replies);
        foreach (byte[] reply in replies)
        {
            _replies.Enqueue(reply);
        }
    }

    public Task SetFeatureAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken)
    {
        Sent.Add(report.ToArray());
        return Task.CompletedTask;
    }

    public Task<byte[]> GetFeatureAsync(byte reportId, CancellationToken cancellationToken) =>
        Task.FromResult(_replies.Count > 0 ? _replies.Dequeue() : new byte[ZeroReplyLength]);

    public void Dispose()
    {
    }
}
