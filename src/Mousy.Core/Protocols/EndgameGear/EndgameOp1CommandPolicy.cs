namespace Mousy.Core.Protocols.EndgameGear;

/// <summary>
/// Deny-all for writes: only the firmware read (0x02) and the config load (0x12), with no argument, pass. Store (0x11),
/// factory reset (0x13), the block writes (0x14-0x16), pairing (0x70-0x71) and any report 0xA0 write are Forbidden.
/// </summary>
internal sealed class EndgameOp1CommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report) =>
        EndgameOp1Protocol.IsReadCommand(report) ? CommandKind.Read : CommandKind.Forbidden;
}
