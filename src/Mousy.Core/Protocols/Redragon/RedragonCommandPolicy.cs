namespace Mousy.Core.Protocols.Redragon;

/// <summary>
/// Deny by default: only an F2 memory read of 1 to 8 bytes inside the settings memory passes. Writes (F3), commits (F1),
/// the session bracket (F5) and every other report are Forbidden: a session left open hangs the mouse until replug.
/// </summary>
internal sealed class RedragonCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != RedragonProtocol.ReportLength || report[0] != RedragonProtocol.ReportId || report[1] != RedragonProtocol.ReadCommand)
        {
            return CommandKind.Forbidden;
        }

        int address = report[2] | (report[3] << 8);
        byte length = report[RedragonProtocol.LengthOffset];
        bool isKnownRead = length is >= 1 and <= RedragonProtocol.MaxTransfer
            && address + length <= RedragonProtocol.MemoryEnd
            && !report[RedragonProtocol.ArgumentsEnd..].ContainsAnyExcept((byte)0);
        return isKnownRead ? CommandKind.Read : CommandKind.Forbidden;
    }
}
