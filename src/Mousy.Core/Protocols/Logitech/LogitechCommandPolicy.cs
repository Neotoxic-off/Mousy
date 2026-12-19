namespace Mousy.Core.Protocols.Logitech;

/// <summary>
/// Deny-by-default allowlist of HID++ 2.0 reads (LogitechProtocol.Reads). A request names a feature by its index, which
/// differs per device, so the policy classifies against the index table the device gave in its root getFeature replies:
/// an index the device never named, every write, DFU (0x00C0-0x00C3, 0x00D0), reset (0x1802), onboard-memory writes and
/// every HID++ 1.0 register request are Forbidden. See docs/protocols/logitech-hidpp.md section 5.
/// </summary>
internal sealed class LogitechCommandPolicy : ICommandPolicy
{
    private readonly Dictionary<(byte Device, byte Index), ushort> _features = [];

    /// <summary>Records the feature a device says sits at an index; the latest answer wins.</summary>
    public void Learn(byte device, byte index, ushort feature) => _features[(device, index)] = feature;

    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (!LogitechProtocol.IsMousyRequest(report))
        {
            return CommandKind.Forbidden;
        }

        byte device = report[1];
        byte index = report[2];
        ushort? feature = index == LogitechProtocol.RootIndex
            ? HidppFeature.Root
            : _features.TryGetValue((device, index), out ushort learned) ? learned : null;
        byte function = (byte)(report[3] & 0xF0);
        return feature is { } id && LogitechProtocol.Reads.Contains(new HidppRead(id, function)) ? CommandKind.Read : CommandKind.Forbidden;
    }
}
