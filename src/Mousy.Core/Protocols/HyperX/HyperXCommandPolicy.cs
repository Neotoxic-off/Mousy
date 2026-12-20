namespace Mousy.Core.Protocols.HyperX;

/// <summary>
/// Deny by default: only the reads of HyperXProtocol.Reads pass, with their exact payload. Every write (sub 01 of 32, 36,
/// 40, 50; 42 02 lighting; 20 key pages, including 20 05 key reset) and every other command is Forbidden.
/// </summary>
internal sealed class HyperXCommandPolicy : ICommandPolicy
{
    private const int HeaderLength = 2;

    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != HyperXProtocol.ReportLength)
        {
            return CommandKind.Forbidden;
        }

        foreach (HyperXRead read in HyperXProtocol.Reads)
        {
            int end = HeaderLength + read.Payload.Length;
            if (report[0] == read.ReportId
                && report[1] == read.Sub
                && report[HeaderLength..end].SequenceEqual(read.Payload)
                && !report[end..].ContainsAnyExcept((byte)0))
            {
                return CommandKind.Read;
            }
        }

        return CommandKind.Forbidden;
    }
}
