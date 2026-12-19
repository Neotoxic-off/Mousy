namespace Mousy.Core.Protocols.Vaxee;

/// <summary>
/// Deny-all for writes: only the read commands of VaxeeProtocol.ReadCodes pass. Factory reset (0x17), profile saves
/// (0x16), macros (0x0C) and every write type are Forbidden until a model is validated on real hardware.
/// </summary>
internal sealed class VaxeeCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        bool isKnownRead = report.Length == VaxeeProtocol.ReportLength
            && report[0] == VaxeeProtocol.ReportId
            && report[VaxeeProtocol.HeaderOffset] == VaxeeProtocol.Header
            && report[VaxeeProtocol.TypeOffset] == VaxeeProtocol.ReadType
            && VaxeeProtocol.ReadCodes.Contains(report[VaxeeProtocol.CodeOffset]);
        return isKnownRead ? CommandKind.Read : CommandKind.Forbidden;
    }
}
