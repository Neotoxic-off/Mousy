using System.Buffers.Binary;
using System.Text;

namespace Mousy.Core.Protocols.Keychron;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9: src/keychron/index.ts (ids, report ids, model table),
// src/drivers/keychron/launcher-mouse.ts (status layout, firmware) and src/drivers/keychron/mouse-8k-hid.ts (what a read
// sends). Sources: docs/protocols/keychron-mice.md.

/// <summary>One row of Keychron Launcher's model table (index.ts lines 63-119): its DPI range.</summary>
internal sealed record KeychronModel(string Name, int MinDpi, int MaxDpi);

/// <summary>Keychron Launcher's "8k" mouse protocol: output report 0xB3 asks, input report 0xB4 answers (index.ts lines 11-18).</summary>
internal static class KeychronProtocol
{
    public const ushort UsagePage = 0xFFC1;
    public const ushort Usage = 0x01;

    // Report ID, then the 63-byte command.
    public const int ReportLength = 64;
    public const byte CommandReportId = 0xB3;
    public const byte ReplyReportId = 0xB4;
    public const byte Firmware = 0x04;
    public const byte Status = 0x06;

    // Launcher steps every model's DPI by 50 (launcher-mouse.ts line 21).
    private const int DpiStep = 50;
    private const int DpiStageCount = 5;
    private const int MaxPercent = 100;
    private const byte ChargingFlag = 0x80;
    private const byte LowNibble = 0x0F;

    // Offsets in the Windows report: OpenMouse's status offsets (mouse-8k-hid.ts lines 155-169) plus the report ID.
    private const int ProfileLevelsUsb = 3;
    private const int FirstDpiSlot = 6;
    private const int StageCountOffset = 17;
    private const int BatteryOffset = 20;
    private const int FirstPollingGear = 44;
    private const int PollingGearCount = 6;
    private const int PollingCountOffset = 50;
    private const int FirmwareLengthOffset = 2;
    private const int FirmwareTextOffset = 3;

    // Launcher's POLLING_RATE_VALUE_SCALE: the gear table holds indexes into it (launcher-mouse.ts line 17).
    private static readonly int[] PollingRates = [125, 500, 1000, 2000, 4000, 8000];

    /// <summary>Keychron mice by USB product id, from Launcher's per-model configs (index.ts lines 63-119).</summary>
    public static IReadOnlyDictionary<ushort, KeychronModel> Models { get; } = new Dictionary<ushort, KeychronModel>
    {
        [0xD033] = new("Keychron M3", 100, 26000),
        [0xD035] = new("Keychron M1", 100, 26000),
        [0xD036] = new("Keychron M3 Mini", 100, 26000),
        [0xD03B] = new("Keychron M2", 100, 26000),
        [0xD03D] = new("Keychron M2 Mini", 100, 26000),
        [0xD03F] = new("Keychron M6", 100, 26000),
        [0xD043] = new("Keychron M4", 100, 26000),
        [0xD044] = new("Keychron M7", 100, 26000),
        [0xD048] = new("Keychron M5 8K", 50, 30000),
        [0xD049] = new("Keychron M6 8K", 50, 30000),
        [0xD04A] = new("Keychron M3 KM", 50, 26000),
        [0xD04C] = new("Keychron M3 Combo", 50, 12000),
        [0xD04D] = new("Keychron M2 Mini Combo", 50, 26000),
        [0xD04E] = new("Keychron M3 Combo", 50, 12000),
        [0xD04F] = new("Keychron M3 Mini", 50, 12000),
        [0xD050] = new("Keychron M3 8K", 50, 30000),
        [0xD051] = new("Keychron M3 Mini 8K", 50, 30000),
        [0xD052] = new("Keychron M2 8K", 50, 30000),
        [0xD053] = new("Keychron M4 8K", 50, 30000),
        [0xD054] = new("Keychron M1 8K", 50, 30000),
        [0xD055] = new("Keychron M2 Mini 8K", 50, 30000),
        [0xD056] = new("Keychron M7 8K", 50, 30000),
        [0xD058] = new("Keychron BM22", 100, 2400),
        [0xD059] = new("Keychron M1", 100, 26000),
        [0xD060] = new("Keychron M6", 100, 26000),
        [0xD061] = new("Keychron BM24", 100, 2400),
        [0xD062] = new("Keychron BM25", 100, 2400),
        [0xD063] = new("Keychron BM26", 100, 2400),
        [0xD064] = new("Keychron M6", 50, 12000),
        [0xD067] = new("Keychron M6 SE", 50, 12000),
        [0xD068] = new("Keychron M5", 50, 12000),
        [0xD069] = new("Keychron M7", 50, 12000),
        [0xD06B] = new("Keychron LM7", 50, 26000),
        [0xD06C] = new("Keychron LM7 Ultra", 50, 30000),
        [0xD06D] = new("Keychron G4", 50, 30000),
        [0xD06E] = new("Keychron G3", 50, 30000),
        [0xD06F] = new("Keychron G5", 50, 30000),
        [0xD070] = new("Keychron BM27", 100, 2400),
        [0xD073] = new("Keychron M5 SE", 100, 2400),
        [0xD074] = new("Keychron G3 HE", 50, 30000),
        [0xD075] = new("Keychron M8", 50, 30000),
        [0xD076] = new("Keychron M3 V2", 50, 26000),
        [0xD079] = new("Keychron BM28", 100, 2400),
        [0xD080] = new("Keychron G4 HE", 50, 30000),
        [0xD082] = new("Keychron BM28 8K", 50, 6000),
        [0xD083] = new("Keychron G3 HE", 50, 40000),
        [0xD084] = new("Keychron T1 HE", 100, 2400),
        [0xD086] = new("Keychron G6 HE 8K", 50, 40000),
        [0xD087] = new("Keychron G5 HE", 50, 40000),
        [0xD08A] = new("Keychron M6 HE 8K", 50, 30000),
        [0xD08C] = new("Keychron G10 HE", 50, 30000),
        [0xD091] = new("Keychron M8 HE", 50, 30000),
        [0xD092] = new("Keychron G9 HE 8K", 50, 30000),
        [0xD09D] = new("Keychron G6 HE 8K", 50, 40000),
        [0xD0A2] = new("Keychron G6 HE 8K", 50, 40000),
        [0xD0A3] = new("Keychron G3 HE", 50, 40000),
    };

    /// <summary>A payload-free command on report 0xB3, zero padded to the report length.</summary>
    public static byte[] BuildRequest(byte command)
    {
        byte[] report = new byte[ReportLength];
        report[0] = CommandReportId;
        report[1] = command;
        return report;
    }

    /// <summary>A 0xB4 input report that echoes the command at byte 1 (mouse-8k-hid.ts lines 1007, 832).</summary>
    public static bool IsReply(byte[] report, byte command) =>
        report.Length >= ReportLength && report[0] == ReplyReportId && report[1] == command;

    /// <summary>
    /// The status report on the cable: the DPI stages in use, the USB stage and polling gear (low and high nibble of the
    /// USB byte), the gear table and the battery (launcher-mouse.ts lines 61-86, mouse-8k-hid.ts lines 860-883).
    /// </summary>
    // shortcut: reads the USB slot of the per-connection byte and the status DPI and gear table; Bluetooth links and
    // firmware that flags separate X/Y DPI or per-link polling sets (0x02, 0x49, 0x4B) need those reads once seen on hardware.
    public static MouseStatus DecodeStatus(byte[] report, KeychronModel model, string? firmware)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(model);
        int stageCount = CountAt(report, StageCountOffset, DpiStageCount);
        DpiStage[] stages = [.. Enumerable.Range(0, stageCount).Select(stage => DecodeDpi(report, stage))];
        byte usbLevels = report[ProfileLevelsUsb];
        int activeStage = IndexBelow(usbLevels & LowNibble, stageCount, "DPI stage");
        int gearCount = CountAt(report, PollingCountOffset, PollingGearCount);
        int activeGear = IndexBelow(usbLevels >> 4, gearCount, "polling gear");
        int[] rates = [.. Enumerable.Range(0, gearCount).Select(gear => DecodePollingRate(report, gear)).Distinct().Order()];
        return new MouseStatus(
            firmware,
            DecodeBattery(report[BatteryOffset]),
            stages,
            activeStage,
            DecodePollingRate(report, activeGear),
            new MouseLimits(model.MinDpi, model.MaxDpi, DpiStep, rates),
            []);
    }

    /// <summary>The 0x04 reply: byte 2 is the length of the ASCII version that starts at byte 3 (launcher-mouse.ts lines 154-164).</summary>
    public static string? DecodeFirmware(byte[] report)
    {
        ArgumentNullException.ThrowIfNull(report);
        int length = Math.Min(report[FirmwareLengthOffset], report.Length - FirmwareTextOffset);
        string text = Encoding.ASCII.GetString([.. report.Skip(FirmwareTextOffset).Take(length).Where(character => character is >= 0x20 and < 0x7F)]).Trim();
        return text.Length == 0 ? null : text;
    }

    // Byte 19 of the status: percent in bits 0-6, charging in bit 7; above 100 is unknown.
    private static BatteryStatus DecodeBattery(byte value)
    {
        int percent = value & ~ChargingFlag;
        return new BatteryStatus(percent <= MaxPercent ? percent : null, (value & ChargingFlag) != 0);
    }

    private static DpiStage DecodeDpi(byte[] report, int stage)
    {
        int dpi = BinaryPrimitives.ReadUInt16LittleEndian(report.AsSpan(FirstDpiSlot + (stage * 2)));
        return new DpiStage(dpi, dpi);
    }

    // A count outside 1..max is a malformed reply: rejected, never replaced by a default.
    private static int CountAt(byte[] report, int offset, int max) => report[offset] > 0 && report[offset] <= max
        ? report[offset]
        : throw new InvalidDataException($"Keychron status report: count {report[offset]} at byte {offset} is outside 1-{max}.");

    private static int IndexBelow(int index, int count, string name) => index < count
        ? index
        : throw new InvalidDataException($"Keychron status report: active {name} {index} is not below the count {count}.");

    private static int DecodePollingRate(byte[] report, int gear)
    {
        int rateIndex = gear < PollingGearCount ? report[FirstPollingGear + gear] : PollingRates.Length;
        return rateIndex < PollingRates.Length
            ? PollingRates[rateIndex]
            : throw new InvalidDataException($"Keychron status report: polling gear {gear} holds no known rate.");
    }
}
