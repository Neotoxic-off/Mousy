namespace Mousy.Core.Protocols.Razer;

/// <summary>
/// Deny by default: only a report of the exact length, report ID 0, and a (class, id, data size) among the 11 reads of
/// docs/protocols/razer.md section 6 is a read. Everything else is Forbidden: every write, device mode (00/04), dongle
/// pairing (00/41, 00/42, 00/46) and any unknown command. Razer is read-only, so nothing is ever a Write.
/// </summary>
internal sealed class RazerCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != RazerProtocol.ReportLength || report[0] != RazerProtocol.ReportId)
        {
            return CommandKind.Forbidden;
        }

        RazerCommand command = new(report[RazerProtocol.ClassOffset], report[RazerProtocol.IdOffset], report[RazerProtocol.DataSizeOffset]);
        return RazerProtocol.Reads.Contains(command) ? CommandKind.Read : CommandKind.Forbidden;
    }
}
