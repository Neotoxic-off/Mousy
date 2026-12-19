namespace Mousy.Core.Protocols.Glorious;

/// <summary>
/// Deny-all for writes: only firmware (0x01), settings (0x11) and debounce (0x1A) reads with a zero argument pass. The
/// settings write (report 4 or 6), debounce write (0x1A with an argument), profile switch (0x02 with an argument),
/// macros (0x30) and DFU (0x75) are Forbidden.
/// </summary>
internal sealed class GloriousSinowealthCommandPolicy : ICommandPolicy
{
    public CommandKind Classify(ReadOnlySpan<byte> report) =>
        GloriousSinowealthProtocol.IsReadCommand(report) ? CommandKind.Read : CommandKind.Forbidden;
}
