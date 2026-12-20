namespace Mousy.Core.Protocols.Keychron;

/// <summary>
/// Deny by default: only the payload-free status (0x06) and firmware (0x04) requests on report 0xB3 pass. Every setting
/// write (report 0xB5, 0x40-0x4A, button 0x52, lighting 0x24), wireless DFU 0xAA, factory test 0xAB, factory reset
/// 0xA7 0x11 and any other report are Forbidden.
/// </summary>
internal sealed class KeychronCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        bool isKnownRead = report.Length == KeychronProtocol.ReportLength
            && report[0] == KeychronProtocol.CommandReportId
            && report[1] is KeychronProtocol.Status or KeychronProtocol.Firmware
            && !report[2..].ContainsAnyExcept((byte)0);
        return isKnownRead ? CommandKind.Read : CommandKind.Forbidden;
    }
}
