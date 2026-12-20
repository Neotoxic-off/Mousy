namespace Mousy.Core.Protocols.HyperX;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9: src/hyperx/universal.ts (NGENUITY 3.x framing, reads,
// decoders) and src/drivers/hyperx/universal-hid.ts (what a status read sends). Sources: docs/protocols/hyperx.md.

/// <summary>One mouse id and the vendor collection its NGENUITY 3.x channel sits on (universal.ts lines 75-156).</summary>
internal sealed record HyperXModel(ushort ProductId, string Name, string Connection, ushort UsagePage, ushort Usage);

/// <summary>One read: its output report id (the command), sub-command and payload. The reply comes on id + 1.</summary>
internal sealed record HyperXRead(byte ReportId, byte Sub, byte[] Payload);

/// <summary>The enabled DPI stages, the active one among them, and the polling rate.</summary>
internal sealed record HyperXDpiTable(IReadOnlyList<DpiStage> Stages, int ActiveStage, int PollingRateHz);

internal static class HyperXProtocol
{
    // Numbered reports: report id, then 63 bytes (universal.ts lines 10-15).
    public const int ReportLength = 64;

    private const int HeaderLength = 2;
    private const int MaxStages = 5;
    private const int StageLength = 5;
    private const int StagesOffset = 4;
    private const int DpiUnit = 50;
    private const int MaxPercent = 100;
    private const int MouseFirmwareOffset = 46;
    private const byte LiveSlot = 0;

    public static readonly HyperXRead DeviceInfo = new(0x10, 0x01, []);
    public static readonly HyperXRead DpiTable = new(0x32, 0x02, [LiveSlot]);
    public static readonly HyperXRead Battery = new(0x50, 0x02, []);

    /// <summary>Every request Mousy sends; no other command is ever built.</summary>
    public static readonly IReadOnlyList<HyperXRead> Reads = [DeviceInfo, DpiTable, Battery];

    public static readonly MouseLimits Limits = new(50, 26_000, 50, [125, 250, 500, 1000]);

    // One bit per rate (universal.ts lines 392-404).
    private static readonly Dictionary<byte, int> PollingRates = new()
    {
        [0x40] = 125,
        [0x20] = 250,
        [0x10] = 500,
        [0x08] = 1000,
        [0x04] = 2000,
        [0x02] = 4000,
        [0x01] = 8000,
    };

    /// <summary>[report id, sub, payload], zero padded (universal.ts lines 197-209, 447-452).</summary>
    public static byte[] BuildRequest(HyperXRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        byte[] report = new byte[ReportLength];
        report[0] = read.ReportId;
        report[1] = read.Sub;
        read.Payload.CopyTo(report, HeaderLength);
        return report;
    }

    /// <summary>
    /// The reply without its report id, so index 0 is the sub-command and OpenMouse's offsets apply as they are; null
    /// when the report is not the reply to the read (universal.ts lines 235-242).
    /// </summary>
    public static byte[]? ParseReply(byte[] report, HyperXRead read)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(read);
        bool answers = report.Length == ReportLength && report[0] == read.ReportId + 1 && report[1] == read.Sub;
        return answers ? report[1..] : null;
    }

    /// <summary>Byte 1 polling code, 2 enabled-stage mask, 3 active slot, then 5 bytes per slot: u16 LE (DPI / 50 - 1), RGB (universal.ts lines 454-505).</summary>
    public static HyperXDpiTable DecodeDpiTable(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        int pollingRate = PollingRates.TryGetValue(data[1], out int hertz)
            ? hertz
            : throw new InvalidDataException($"HyperX DPI table holds unknown polling code 0x{data[1]:X2}.");
        int[] enabled = [.. Enumerable.Range(0, MaxStages).Where(slot => ((data[2] >> slot) & 1) != 0)];
        int active = Array.IndexOf(enabled, data[3]);
        if (active < 0)
        {
            throw new InvalidDataException($"HyperX DPI table names slot {data[3]} active, which is not enabled (mask 0x{data[2]:X2}).");
        }

        return new HyperXDpiTable([.. enabled.Select(slot => StageAt(data, slot))], active, pollingRate);
    }

    /// <summary>Byte 1 percent (above 100 is unknown), byte 2 charge state: 1 charging (universal.ts lines 326-365).</summary>
    public static BatteryStatus DecodeBattery(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new BatteryStatus(data[1] <= MaxPercent ? data[1] : null, data[2] == 1);
    }

    /// <summary>The mouse firmware, u16 LE BCD at 46-47: 0x1101 is 1.1.0.1; null when zero or not BCD (universal.ts lines 256-300).</summary>
    public static string? DecodeFirmware(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        byte low = data[MouseFirmwareOffset];
        byte high = data[MouseFirmwareOffset + 1];
        int[] digits = [high >> 4, high & 0x0F, low >> 4, low & 0x0F];
        bool isVersion = (low | high) != 0 && digits.All(digit => digit <= 9);
        return isVersion ? string.Join('.', digits) : null;
    }

    private static DpiStage StageAt(byte[] data, int slot)
    {
        int offset = StagesOffset + (slot * StageLength);
        int dpi = ((data[offset] | (data[offset + 1] << 8)) + 1) * DpiUnit;
        return new DpiStage(dpi, dpi);
    }
}
