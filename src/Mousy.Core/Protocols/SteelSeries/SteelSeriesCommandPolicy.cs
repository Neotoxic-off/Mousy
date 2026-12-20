namespace Mousy.Core.Protocols.SteelSeries;

/// <summary>
/// Deny by default, per model: only that model's battery and firmware requests pass, byte for byte. Every setter, the
/// save commands (`09`, `11 00`, `51 00`) and restore factory default (`91`) are Forbidden.
/// </summary>
internal sealed class SteelSeriesCommandPolicy(SteelSeriesModel model, int reportLength) : ICommandPolicy
{
    private readonly byte[][] _reads =
    [
        .. new[] { model.Battery?.Command, model.Firmware?.Command }
            .OfType<byte[]>()
            .Select(command => SteelSeriesProtocol.BuildRequest(command, reportLength)),
    ];

    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        foreach (byte[] read in _reads)
        {
            if (report.SequenceEqual(read))
            {
                return CommandKind.Read;
            }
        }

        return CommandKind.Forbidden;
    }
}
