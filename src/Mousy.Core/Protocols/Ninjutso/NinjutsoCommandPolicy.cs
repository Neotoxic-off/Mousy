namespace Mousy.Core.Protocols.Ninjutso;

/// <summary>
/// Deny-all for writes: only the profile, firmware, paired-id and settings-block reads pass, byte for byte. Every report-5
/// setter, the report-4 macro write (7) and the unnamed commands 12, 25, 41 and 45 are Forbidden.
/// </summary>
internal sealed class NinjutsoCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report) =>
        NinjutsoProtocol.IsReadRequest(report) ? CommandKind.Read : CommandKind.Forbidden;
}
