namespace Mousy.Core.Protocols.Report8;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9d: src/pulsar/index.ts (framing, checksum, flash map,
// polling and DPI codecs), src/gwolves/index.ts (reply checks, polling table, stage count) and src/atk/index.ts (per-axis
// DPI flags, PAW3395SE codes). Sources per command and the never-send list: docs/protocols/report8-flash.md.

/// <summary>How a model stores the DPI of one axis: a value byte plus a flag nibble.</summary>
internal enum Report8DpiFormat
{
    /// <summary>Pulsar's own vendor id: 10 DPI steps up to 10,000, 50 DPI steps above (flag bit 1), doubled by flag bit 0.</summary>
    TenStep,

    /// <summary>50 DPI steps; flag bits 0 and 1 each double the value (GravaStar's reading, which covers G-Wolves').</summary>
    FiftyStep,

    /// <summary>The PAW3395SE's sparse code table (VXE R1 SE family): 50 DPI per valid code, doubled by flag bit 1.</summary>
    Paw3395Se,
}

/// <summary>What the driver needs to know about a catalog model.</summary>
internal sealed record Report8Model(MouseLimits Limits, Report8DpiFormat DpiFormat);

/// <summary>A flash read: the address and the number of bytes (1 to 10) the request asks for.</summary>
internal readonly record struct FlashRead(ushort Address, byte Length);

/// <summary>
/// The 16-byte frame on report 0x08: command, status, address (big-endian), length, 10 data bytes, then a checksum that
/// makes the report ID and the 16 bytes sum to 0x55. Every value in flash is followed by 0x55 minus itself.
/// </summary>
internal static class Report8Protocol
{
    public const byte ReportId = 0x08;
    public const int ReportLength = 17;
    public const int CommandOffset = 1;
    public const int StatusOffset = 2;
    public const int AddressOffset = 3;
    public const int LengthOffset = 5;
    public const int DataOffset = 6;
    public const int MaxDataLength = 10;
    public const int MaxDpiStages = 8;

    public const byte ReadBattery = 0x04;
    public const byte ReadFlash = 0x08;
    public const byte ReadFirmware = 0x12;
    public const byte ReadReceiverFirmware = 0x1D;

    // The end of the settings block OpenMouse reads (PULSAR_FLASH.performanceTime + 2); no flash read goes past it.
    public const int ReadableFlashEnd = 0x00B9;

    // Polling rate, DPI stage count and active stage, each with its check byte (GWOLVES_ADDRESS 0x00, 0x02, 0x04).
    public static readonly FlashRead SystemRow = new(0x0000, 6);
    public static readonly FlashRead LiftOff = new(0x000A, 2);

    // Debounce at 0xA9, Motion Sync at 0xAB.
    public static readonly FlashRead DebounceAndMotionSync = new(0x00A9, 4);

    /// <summary>The commands that carry no address; with 0x08 flash reads, the only ones Mousy sends.</summary>
    public static IReadOnlySet<byte> PlainReads { get; } = new HashSet<byte>([ReadBattery, ReadFirmware, ReadReceiverFirmware]);

    // Lift-off in tenths of a millimetre, as the WLMOUSE driver reports it: code 3 is 0.7 mm, 1 is 1 mm, 2 is 2 mm.
    public static readonly int[] LiftOffChoices = [7, 10, 20];
    public static readonly int[] DebounceChoices = [.. Enumerable.Range(0, 16)];
    public static readonly int[] OffOn = [0, 1];

    private const int ChecksumTotal = 0x55;
    private const ushort DpiTableAddress = 0x000C;
    private const byte DpiStageLength = 4;
    private const int DoubleFlag = 0x01;
    private const int HighRangeFlag = 0x02;
    private const int TenStepUnit = 10;
    private const int FiftyStepUnit = 50;
    private const int HighRangeBase = 10050;
    private const int Paw3395SeDoublingFloor = 5000;
    private const int Paw3395SeLastCode = 235;
    private const int MaxBatteryPercent = 100;

    private static readonly Dictionary<int, int> PollingByCode = new()
    {
        [8] = 125,
        [4] = 250,
        [2] = 500,
        [1] = 1000,
        [16] = 2000,
        [32] = 4000,
        [64] = 8000,
    };

    private static readonly Dictionary<int, int> LiftOffByCode = new() { [3] = 7, [1] = 10, [2] = 20 };

    // Codes the PAW3395SE skips (OpenMouse src/atk/index.ts PAW3395SE_INVALID_CODES).
    private static readonly HashSet<int> Paw3395SeSkippedCodes =
    [
        7, 13, 20, 26, 33, 40, 46, 53, 60, 66, 73, 80, 86, 93, 100, 106, 113, 120, 126, 133, 140, 146, 153, 160, 166,
        173, 180, 186, 193, 200, 206, 213, 220, 226, 233,
    ];

    private static readonly int[] Paw3395SeCodes =
        [.. Enumerable.Range(1, Paw3395SeLastCode).Where(code => !Paw3395SeSkippedCodes.Contains(code))];

    public static byte[] BuildRequest(byte command) => Frame(command, new FlashRead(0, 0));

    public static byte[] BuildFlashRead(FlashRead read)
    {
        if (read.Length is < 1 or > MaxDataLength)
        {
            throw new ArgumentOutOfRangeException(nameof(read), read.Length, $"A flash read takes 1 to {MaxDataLength} bytes.");
        }

        return Frame(ReadFlash, read);
    }

    /// <summary>The flash read of one DPI stage's 4-byte record.</summary>
    public static FlashRead DpiStageRead(int stage) => new((ushort)(DpiTableAddress + (stage * DpiStageLength)), DpiStageLength);

    public static bool IsReadableFlash(int address, int length) => length is >= 1 and <= MaxDataLength && address + length <= ReadableFlashEnd;

    public static bool IsValidFrame(ReadOnlySpan<byte> frame) =>
        frame.Length == ReportLength && frame[0] == ReportId && frame[^1] == Checksum(frame[..^1]);

    /// <summary>A report answering this request: same command, and for a flash read the same address and length.</summary>
    public static bool IsReplyTo(byte[] report, byte[] request)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(request);
        return report.Length == ReportLength && report[0] == ReportId && report[CommandOffset] == request[CommandOffset]
            && (request[CommandOffset] != ReadFlash || report.AsSpan(AddressOffset, 3).SequenceEqual(request.AsSpan(AddressOffset, 3)));
    }

    /// <summary>The data of an accepted reply; null for a bad checksum or a non-zero status (mouse asleep, command refused).</summary>
    public static byte[]? ParseReply(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        if (!IsValidFrame(reply) || reply[StatusOffset] != 0 || reply[LengthOffset] > MaxDataLength)
        {
            return null;
        }

        return reply[DataOffset..(DataOffset + reply[LengthOffset])];
    }

    /// <summary>The value at offset when its check byte follows it; null otherwise.</summary>
    public static int? CheckedByte(ReadOnlySpan<byte> data, int offset) =>
        data.Length >= offset + 2 && ((data[offset] + data[offset + 1]) & 0xFF) == ChecksumTotal ? data[offset] : null;

    public static int? DecodePollingRate(int code) => PollingByCode.TryGetValue(code, out int hertz) ? hertz : null;

    public static int? DecodeLiftOff(int code) => LiftOffByCode.TryGetValue(code, out int tenths) ? tenths : null;

    /// <summary>A 4-byte stage record: X value, Y value, flags (X low nibble, Y high nibble), check byte.</summary>
    public static DpiStage? DecodeDpiStage(ReadOnlySpan<byte> record, Report8DpiFormat format)
    {
        if (record.Length < DpiStageLength || ((record[0] + record[1] + record[2] + record[3]) & 0xFF) != ChecksumTotal)
        {
            return null;
        }

        int? x = DecodeAxis(record[0], record[2] & 0x0F, format);
        int? y = DecodeAxis(record[1], record[2] >> 4, format);
        return x is { } xDpi && y is { } yDpi ? new DpiStage(xDpi, yDpi) : null;
    }

    /// <summary>Battery data: percent, then 1 while charging; a percent above 100 is unknown.</summary>
    public static BatteryStatus DecodeBattery(ReadOnlySpan<byte> data) =>
        data.Length < 2 ? new BatteryStatus(null, false) : new BatteryStatus(data[0] <= MaxBatteryPercent ? data[0] : null, data[1] == 1);

    /// <summary>Major, then minor shown as two hex digits, as the vendor apps print it (0x01 0x20 is "1.20").</summary>
    public static string? DecodeFirmware(ReadOnlySpan<byte> data) => data.Length < 2 ? null : $"{data[0]}.{data[1]:x2}";

    private static int? DecodeAxis(byte value, int nibble, Report8DpiFormat format)
    {
        int code = (((nibble >> 2) & 0x03) << 8) | value;
        return format switch
        {
            Report8DpiFormat.TenStep => TenStep(code, nibble),
            Report8DpiFormat.FiftyStep => FiftyStep(code, nibble),
            Report8DpiFormat.Paw3395Se => Paw3395Se(value, nibble),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown report-8 DPI format."),
        };
    }

    private static int TenStep(int code, int nibble)
    {
        int dpi = (nibble & HighRangeFlag) != 0 ? HighRangeBase + (code * FiftyStepUnit) : (code + 1) * TenStepUnit;
        return (nibble & DoubleFlag) != 0 ? dpi * 2 : dpi;
    }

    private static int FiftyStep(int code, int nibble)
    {
        int dpi = (code + 1) * FiftyStepUnit;
        dpi = (nibble & DoubleFlag) != 0 ? dpi * 2 : dpi;
        return (nibble & HighRangeFlag) != 0 ? dpi * 2 : dpi;
    }

    private static int? Paw3395Se(byte value, int nibble)
    {
        int index = Array.IndexOf(Paw3395SeCodes, (int)value);
        if ((nibble & ~HighRangeFlag) != 0 || index < 0)
        {
            return null;
        }

        int dpi = (index + 1) * FiftyStepUnit;
        if ((nibble & HighRangeFlag) == 0)
        {
            return dpi;
        }

        return dpi > Paw3395SeDoublingFloor ? dpi * 2 : null;
    }

    private static byte[] Frame(byte command, FlashRead read)
    {
        byte[] report = new byte[ReportLength];
        report[0] = ReportId;
        report[CommandOffset] = command;
        report[AddressOffset] = (byte)(read.Address >> 8);
        report[AddressOffset + 1] = (byte)read.Address;
        report[LengthOffset] = read.Length;
        report[^1] = Checksum(report.AsSpan(0, ReportLength - 1));
        return report;
    }

    private static byte Checksum(ReadOnlySpan<byte> body)
    {
        int sum = 0;
        foreach (byte value in body)
        {
            sum += value;
        }

        return (byte)((ChecksumTotal - sum) & 0xFF);
    }
}
