using System.Text;

namespace Mousy.Core.Protocols.Finalmouse;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9: src/finalmouse/index.ts (framing, commands, reply
// decoding, battery curve) and src/drivers/finalmouse/hid.ts (what a status read sends). Sources: docs/protocols/finalmouse.md.

/// <summary>
/// What differs between the Ultralight X and the Starlight X: the report ids (index.ts lines 1-14), whether lift-off and
/// Motion Sync are user settings (hid.ts lines 137-140, 191-199), and the polling choices (none on the Starlight X).
/// </summary>
internal sealed record FinalmouseModel(byte OutputReportId, byte InputReportId, bool HasLiftOffAndMotionSync, MouseLimits Limits);

/// <summary>One read: the request command and the reply commands that answer it, with their shortest payload.</summary>
internal sealed record FinalmouseRead(byte Request, IReadOnlyList<byte> Replies, int MinPayloadLength);

/// <summary>A reply report's command and payload.</summary>
internal sealed record FinalmouseReply(byte Command, byte[] Payload);

internal static class FinalmouseProtocol
{
    // Report ID, then xpanel's 63 bytes: inner length, 0x80 | command, payload length, payload (index.ts lines 503-512).
    public const int ReportLength = 64;
    public const ushort UsagePage = 0xFF00;
    public const byte RequestFlag = 0x80;
    public const byte EmptyRequestLength = 2;

    // "wake/all" makes the mouse send its status as a burst of input reports; 21 asks for the Ultralight X lift-off.
    public const byte WakeAll = 96;
    public const byte LiftOff = 21;

    private const int HeaderLength = 4;
    private const byte StarlightOutput = 0x01;
    private const byte StarlightInput = 0x02;
    private const byte UltralightOutput = 0x04;
    private const byte UltralightInput = 0x05;
    private const byte BatteryVoltageReply = 5;
    private const int MaxPercent = 100;
    private const int MillimetreInTenths = 10;

    // The Ultralight X answers DPI and polling as 3 and 4, the Starlight X as 16 and 17 (index.ts lines 532-543).
    public static readonly FinalmouseRead Dpi = new(WakeAll, [3, 16], 2);
    public static readonly FinalmouseRead PollingRate = new(WakeAll, [4, 17], 2);

    // 38 is the state of charge, preferred by OpenMouse over 5, the battery voltage (hid.ts line 202).
    public static readonly FinalmouseRead Battery = new(WakeAll, [38, BatteryVoltageReply], 2);
    public static readonly FinalmouseRead Charging = new(WakeAll, [37], 1);
    public static readonly FinalmouseRead Firmware = new(WakeAll, [12], 1);
    public static readonly FinalmouseRead MotionSync = new(WakeAll, [18], 1);
    public static readonly FinalmouseRead LiftOffDistance = new(LiftOff, [LiftOff], 1);

    public static readonly int[] OffOn = [0, 1];

    // The Ultralight X reports its legacy stops 1 and 2 mm (hid.ts lines 281-285), in tenths of a millimetre.
    public static readonly int[] LiftOffChoices = [10, 20];

    // xpanel's battery voltage calibration (index.ts lines 657-673).
    private static readonly double[] Volts = [3, 3.62, 3.66, 3.74, 3.88, 4.17, 4.38];
    private static readonly double[] Percents = [0.2, 5, 10, 25, 50, 75, 100];

    private static readonly FinalmouseModel UltralightX =
        new(UltralightOutput, UltralightInput, HasLiftOffAndMotionSync: true, new MouseLimits(50, 26000, 1, [500, 1000, 2000, 4000, 8000]));

    // PerfectPolling: a fixed rate, nothing to choose (OpenMouse docs/finalmouse-testing.md).
    private static readonly FinalmouseModel StarlightX =
        new(StarlightOutput, StarlightInput, HasLiftOffAndMotionSync: false, new MouseLimits(50, 26000, 1, []));

    /// <summary>One row per product id OpenMouse's driver claims (drivers/finalmouse/hid.ts lines 65-79).</summary>
    public static IReadOnlyDictionary<ushort, FinalmouseModel> Models { get; } = new Dictionary<ushort, FinalmouseModel>
    {
        [0x0100] = UltralightX,
        [0x0300] = StarlightX,
        [0x0301] = StarlightX,
        [0x0310] = StarlightX,
        [0x0311] = StarlightX,
    };

    /// <summary>The (output report id, command) pairs Mousy sends; every other pair is never sent.</summary>
    public static IReadOnlySet<(byte ReportId, byte Command)> Requests { get; } = new HashSet<(byte ReportId, byte Command)>
    {
        (UltralightOutput, WakeAll),
        (UltralightOutput, LiftOff),
        (StarlightOutput, WakeAll),
    };

    /// <summary>A command with no payload: [report id, 02, 80 | command, 00], zero padded.</summary>
    public static byte[] BuildRequest(byte reportId, byte command)
    {
        byte[] report = new byte[ReportLength];
        report[0] = reportId;
        report[1] = EmptyRequestLength;
        report[2] = (byte)(RequestFlag | command);
        return report;
    }

    /// <summary>The reply when the report is an input report of this model answering the read; null otherwise.</summary>
    public static FinalmouseReply? ParseReply(byte[] report, byte inputReportId, FinalmouseRead read)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(read);
        if (report.Length < HeaderLength || report[0] != inputReportId || !read.Replies.Contains(report[2]))
        {
            return null;
        }

        int payloadLength = report[3];
        bool fits = payloadLength >= read.MinPayloadLength && payloadLength <= report[1] - 2 && HeaderLength + payloadLength <= report.Length;
        return fits ? new FinalmouseReply(report[2], report[HeaderLength..(HeaderLength + payloadLength)]) : null;
    }

    public static int DecodeUInt16(byte[] payload) => payload[0] | (payload[1] << 8);

    public static BatteryStatus DecodeBattery(FinalmouseReply? battery, FinalmouseReply? charging)
    {
        int? percent = battery switch
        {
            null => null,
            { Command: BatteryVoltageReply } => PercentOfMillivolts(DecodeUInt16(battery.Payload)),
            _ => battery.Payload[0] <= MaxPercent ? battery.Payload[0] : null,
        };
        return new BatteryStatus(percent, charging?.Payload[0] == 1);
    }

    /// <summary>The ASCII version without its terminator and trailing spaces (index.ts lines 689-692).</summary>
    public static string DecodeFirmware(byte[] payload) => Encoding.ASCII.GetString(payload, 0, payload.Length - 1).TrimEnd('\0', ' ');

    public static int DecodeMotionSync(byte[] payload) => payload[0] == 1 ? 1 : 0;

    /// <summary>Tenths of a millimetre; null for a stop other than 1 or 2 mm.</summary>
    public static int? DecodeLiftOff(byte[] payload) => payload[0] is 1 or 2 ? payload[0] * MillimetreInTenths : null;

    /// <summary>Linear between xpanel's calibration points, rounded like JavaScript's Math.round.</summary>
    public static int PercentOfMillivolts(int millivolts)
    {
        double volts = millivolts / 1000.0;
        if (volts >= Volts[^1])
        {
            return MaxPercent;
        }

        int upper = Array.FindIndex(Volts, point => point >= volts);
        if (upper <= 0)
        {
            return 0;
        }

        double fraction = (volts - Volts[upper - 1]) / (Volts[upper] - Volts[upper - 1]);
        return (int)Math.Round(Percents[upper - 1] + ((Percents[upper] - Percents[upper - 1]) * fraction), MidpointRounding.AwayFromZero);
    }
}
