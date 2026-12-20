namespace Mousy.Core.Protocols.SteelSeries;

/// <summary>
/// One read of a SteelSeries mouse: the command written after report id 0, the reply bytes rivalcfg reads from the next
/// input report, and how to decode them.
/// </summary>
internal sealed record SteelSeriesRead<T>(byte[] Command, int ReplyLength, Func<byte[], T> Decode);

/// <summary>The reads one model answers; null when it has no such read (rivalcfg defines none).</summary>
internal sealed record SteelSeriesModel(SteelSeriesRead<BatteryStatus>? Battery, SteelSeriesRead<string>? Firmware);

/// <summary>
/// SteelSeries output-report framing, pure encode and decode. Ported from rivalcfg (WTFPL) and OpenMouse mouse-protocol
/// src/steelseries (AGPL-3.0, commit 69cc6b9); see docs/protocols/steelseries.md.
/// </summary>
internal static class SteelSeriesProtocol
{
    public const byte ReportId = 0x00;

    /// <summary>Report id plus the longest command (2 bytes) or reply (3 bytes) Mousy uses.</summary>
    public const int MinimumReportLength = 4;

    private const byte ChargingFlag = 0x80;
    private const int PercentPerStep = 5;
    private const int FullPercent = 100;

    // rivalcfg _patch_command (aerox3_wireless_wireless.py line 3): a 2.4 GHz receiver relays a command with 0x40 in byte 0.
    private const byte ReceiverFlag = 0x40;
    private const byte SteppedBatteryCommand = 0x92;
    private const int SteppedBatteryReplyLength = 2;
    private const byte PercentBatteryCommand = 0xAA;
    private const byte PercentBatterySelector = 0x01;
    private const int PercentBatteryReplyLength = 3;
    private const int FirmwareReplyLength = 2;

    /// <summary>`92` (`D2` through a receiver): Aerox 3/5/9 Wireless and Prime Wireless (rivalcfg *_wireless_wired.py battery_level).</summary>
    public static SteelSeriesRead<BatteryStatus> SteppedBattery(bool viaReceiver) =>
        new([viaReceiver ? (byte)(SteppedBatteryCommand | ReceiverFlag) : SteppedBatteryCommand], SteppedBatteryReplyLength, DecodeSteppedBattery);

    /// <summary>`AA 01`: Rival 3 Wireless and Rival 3 Wireless Gen 2 (rivalcfg rival3_wireless.py lines 71-77).</summary>
    public static SteelSeriesRead<BatteryStatus> PercentBattery { get; } =
        new([PercentBatteryCommand, PercentBatterySelector], PercentBatteryReplyLength, DecodePercentBattery);

    /// <summary>`&lt;command&gt; 00`, answered by two version bytes (rivalcfg mouse.py firmware_version_tuple).</summary>
    public static SteelSeriesRead<string> Firmware(byte command) => new([command, 0x00], FirmwareReplyLength, DecodeFirmware);

    /// <summary>Report id 0, the command, zero padding up to the collection's output report length.</summary>
    public static byte[] BuildRequest(byte[] command, int reportLength)
    {
        ArgumentNullException.ThrowIfNull(command);
        byte[] request = new byte[reportLength];
        command.CopyTo(request, 1);
        return request;
    }

    /// <summary>The reply bytes after the report id; null for another report id or a report too short to hold them.</summary>
    public static byte[]? ReplyData(byte[] report, int replyLength)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Length > replyLength && report[0] == ReportId ? report[1..(replyLength + 1)] : null;
    }

    /// <summary>
    /// Byte 1: charging flag in the top bit, a 1-based level in steps of 5 below it, capped at 100 (OpenMouse
    /// aerox5-wireless.ts lines 375-378: a full mouse reports 0x7F). Level 0 has no percent.
    /// </summary>
    public static BatteryStatus DecodeSteppedBattery(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        int level = data[1] & ~ChargingFlag;
        int? percent = level == 0 ? null : Math.Min(FullPercent, (level - 1) * PercentPerStep);
        return new BatteryStatus(percent, (data[1] & ChargingFlag) != 0);
    }

    /// <summary>Byte 0: percent; byte 2: non-zero while charging. A level above 100 has no percent.</summary>
    public static BatteryStatus DecodePercentBattery(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new BatteryStatus(data[0] <= FullPercent ? data[0] : null, data[2] != 0);
    }

    /// <summary>Each byte in decimal, joined by dots, as rivalcfg prints it ("1.33").</summary>
    public static string DecodeFirmware(byte[] data) => string.Join('.', data);
}
