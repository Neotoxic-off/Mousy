namespace Mousy.Core.Protocols.WlMouse;

/// <summary>
/// Deny-by-default allowlist on (target, page, command). Factory reset (page 00 cmd 00), profile reset
/// (page 00 cmd 0D), macro and LCD flash commands are never listed. See docs/protocols/wlmouse.md section 5.
/// Writes: WlMouseProtocol.Writes (polling rate, DPI table, active DPI stage, active profile and its name, button
/// mapping, and the settings: sensor, debounce, sleep, button combinations, receiver screen). Receiver screen images
/// (page 05 commands 00, 04, 05, 09) write the receiver's flash and stay forbidden, as does every other write.
/// </summary>
internal sealed class WlMouseCommandPolicy : ICommandPolicy
{
    private static readonly HashSet<(byte Target, byte Page, byte Code)> Reads =
    [
        Key(WlMouseProtocol.ReadReceiverFirmware),
        Key(WlMouseProtocol.ReadPairedProduct),
        Key(WlMouseProtocol.ReadFirmware),
        Key(WlMouseProtocol.ReadBattery),
        Key(WlMouseProtocol.ReadActiveProfile),
        Key(WlMouseProtocol.ReadPollingRate),
        Key(WlMouseProtocol.ReadDpiStages),
        Key(WlMouseProtocol.ReadActiveDpiStage),
        Key(WlMouseProtocol.ReadProfileCount),
        Key(WlMouseProtocol.ReadProfileName),
        Key(WlMouseProtocol.ReadButtonAction),
        .. WlMouseProtocol.Settings.Select(setting => Key(setting.Read)),
    ];

    private readonly HashSet<(byte Target, byte Page, byte Code)> _writes;

    /// <summary>Writable: the features validated on this very USB id; the writes of every other feature are forbidden.</summary>
    public WlMouseCommandPolicy(IReadOnlySet<DeviceFeature> writable)
    {
        ArgumentNullException.ThrowIfNull(writable);
        _writes = [.. WlMouseProtocol.Writes.Where(feature => writable.Contains(feature.Key)).SelectMany(feature => feature.Value).Select(Key)];
    }

    public CommandKind Classify(ReadOnlySpan<byte> report)
    {
        if (report.Length != WlMouseProtocol.ReportLength || report[0] != WlMouseProtocol.ReportId)
        {
            return CommandKind.Forbidden;
        }

        (byte Target, byte Page, byte Code) key = (report[WlMouseProtocol.TargetOffset], report[WlMouseProtocol.PageOffset], report[WlMouseProtocol.CodeOffset]);
        if (Reads.Contains(key))
        {
            return CommandKind.Read;
        }

        return _writes.Contains(key) ? CommandKind.Write : CommandKind.Forbidden;
    }

    private static (byte Target, byte Page, byte Code) Key(Command command) => (command.Target, command.Page, command.Code);
}
