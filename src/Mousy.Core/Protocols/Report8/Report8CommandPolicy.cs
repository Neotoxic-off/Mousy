namespace Mousy.Core.Protocols.Report8;

/// <summary>
/// Deny-by-default: only battery (0x04), firmware (0x12), receiver firmware (0x1D) and flash reads (0x08) inside the
/// settings block pass, as well-formed frames with nothing in the unused bytes. Every write is a flash write (0x07), so
/// it is Forbidden, as are the handshake (0x01), host control (0x03), pairing, factory reset (0x09), USB upgrade (0x0D),
/// profile switch (0x0F), sensor calibration (0x2E) and every other command: docs/protocols/report8-flash.md section 5.
/// </summary>
internal sealed class Report8CommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (!Report8Protocol.IsValidFrame(report) || report[Report8Protocol.StatusOffset] != 0)
        {
            return CommandKind.Forbidden;
        }

        byte command = report[Report8Protocol.CommandOffset];
        if (Report8Protocol.PlainReads.Contains(command))
        {
            return report[Report8Protocol.AddressOffset..^1].ContainsAnyExcept((byte)0) ? CommandKind.Forbidden : CommandKind.Read;
        }

        int address = (report[Report8Protocol.AddressOffset] << 8) | report[Report8Protocol.AddressOffset + 1];
        bool isAllowedFlashRead = command == Report8Protocol.ReadFlash
            && !report[Report8Protocol.DataOffset..^1].ContainsAnyExcept((byte)0)
            && Report8Protocol.IsReadableFlash(address, report[Report8Protocol.LengthOffset]);
        return isAllowedFlashRead ? CommandKind.Read : CommandKind.Forbidden;
    }
}
