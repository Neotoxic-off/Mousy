namespace Mousy.Core.Protocols.Asus;

/// <summary>
/// Deny by default: only the payload-free reads of AsusProtocol.Reads pass. Every 51 xx setting and lighting write, 50 02
/// profile switch, 50 03 save, 50 04 factory reset and surface calibration is Forbidden.
/// </summary>
internal sealed class AsusCommandPolicy : ICommandPolicy
{
    private const int CommandLength = 3;

    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != AsusProtocol.ReportLength || report[0] != 0 || report[(1 + CommandLength)..].ContainsAnyExcept((byte)0))
        {
            return CommandKind.Forbidden;
        }

        ReadOnlySpan<byte> command = report.Slice(1, CommandLength);
        foreach (AsusRead read in AsusProtocol.Reads)
        {
            if (command.SequenceEqual(read.Command))
            {
                return CommandKind.Read;
            }
        }

        return CommandKind.Forbidden;
    }
}
