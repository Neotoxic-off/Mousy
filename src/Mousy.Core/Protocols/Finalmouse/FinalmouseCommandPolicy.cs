namespace Mousy.Core.Protocols.Finalmouse;

/// <summary>
/// Deny by default: only the payload-free requests of FinalmouseProtocol.Requests pass. Every setter, reboot (1, 8),
/// pairing (40-42), TMR calibration (27, 28, 60), firmware update and OTP (48-50) and every dongle report are Forbidden.
/// </summary>
internal sealed class FinalmouseCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        bool isKnownRead = report.Length == FinalmouseProtocol.ReportLength
            && report[1] == FinalmouseProtocol.EmptyRequestLength
            && (report[2] & FinalmouseProtocol.RequestFlag) != 0
            && FinalmouseProtocol.Requests.Contains((report[0], (byte)(report[2] & ~FinalmouseProtocol.RequestFlag)))
            && !report[3..].ContainsAnyExcept((byte)0);
        return isKnownRead ? CommandKind.Read : CommandKind.Forbidden;
    }
}
