namespace Mousy.Core.Protocols.Redragon;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9: src/redragon/holtek.ts (framing, shared memory map),
// m612.ts (M612 DPI labels), m724.ts (DPI code table the M908 shares), m908.ts (reply base), drivers/redragon/hid.ts
// (what a status read reads). Sources per field: docs/protocols/redragon.md.

/// <summary>
/// What differs between the Holtek models: the constant byte 3 of a read reply adds to the address high byte, the DPI
/// codec, and the limits. The memory map is shared (holtek.ts lines 153-175).
/// </summary>
internal sealed record RedragonModel(byte ReplyAddressBase, Func<byte, byte, int> DecodeDpi, MouseLimits Limits);

internal static class RedragonProtocol
{
    public const byte ReportId = 0x02;

    // Report ID included: [02 F2 addrLo addrHi len 00...] (holtek.ts lines 7-9, 22-23).
    public const int ReportLength = 16;
    public const ushort UsagePage = 0xFFA0;
    public const ushort Usage = 0x01;
    public const byte ReadCommand = 0xF2;
    public const int MaxTransfer = 8;

    // OpenMouse dumped 0x0000-0x04FF with F2 reads on the M908 (captures/redragon-m908/memory-dump.hex).
    public const int MemoryEnd = 0x0500;
    public const int StageCount = 5;
    public const byte SlotLength = 5;
    public const ushort ActiveProfileAddress = 0x002C;
    public const int LengthOffset = 4;
    public const int ArgumentsEnd = 5;

    private const byte ReplyTag = 0x08;
    private const byte ReplyFill = 0xFA;
    private const int ReplyHeaderLength = 8;
    private const int ProfileCount = 5;
    private const ushort PollAddress = 0x0032;
    private const int SlotStride = 6;

    // Per-profile block base: active DPI stage at +0, stage n at +2 + 6n as [enabled, x, xRange, y, yRange].
    private static readonly ushort[] ProfileBases = [0x0042, 0x0102, 0x01B2, 0x0262, 0x0312];

    // Polling code = 1000 / Hz (holtek.ts lines 56-63).
    private static readonly Dictionary<byte, int> PollingByCode = new() { [0x01] = 1000, [0x02] = 500, [0x04] = 250, [0x08] = 125 };
    private static readonly int[] PollingRates = [125, 250, 500, 1000];

    // M612 RDCfg slider labels by position (m612.ts lines 50-70); positions 0-92 are range 0, 93-145 range 1.
    private static readonly int[] M612Labels =
    [
        500, 570, 600, 640, 680, 700, 760, 800, 830, 870, 900, 950, 980, 1000, 1060, 1100,
        1140, 1170, 1200, 1250, 1300, 1330, 1360, 1400, 1440, 1480, 1500, 1550, 1600, 1630, 1670, 1700,
        1740, 1780, 1800, 1860, 1900, 1930, 1970, 2000, 2050, 2090, 2100, 2160, 2200, 2240, 2280, 2300,
        2350, 2400, 2430, 2470, 2500, 2540, 2580, 2600, 2660, 2700, 2730, 2770, 2800, 2850, 2880, 2900,
        2960, 3000, 3040, 3070, 3100, 3150, 3200, 3230, 3260, 3300, 3340, 3380, 3400, 3450, 3500, 3530,
        3570, 3600, 3640, 3680, 3700, 3760, 3800, 3830, 3870, 3900, 3950, 3990, 4000, 4100, 4180, 4250,
        4330, 4400, 4480, 4560, 4630, 4700, 4780, 4860, 4940, 5000, 5100, 5160, 5240, 5300, 5400, 5470,
        5540, 5600, 5700, 5770, 5850, 5900, 6000, 6080, 6150, 6230, 6300, 6380, 6460, 6530, 6600, 6680,
        6760, 6840, 6900, 7000, 7060, 7140, 7200, 7300, 7370, 7440, 7500, 7600, 7670, 7750, 7800, 7900,
        7980, 8000,
    ];

    private const int M612RangeOneFirstPosition = 93;
    private const int M612RangeZeroOffset = 14;
    private const int M612RangeOneOffset = 39;

    // RDCfg model 0xCFF: the code of 100 * (i + 2) DPI; range 1 doubles it (m724.ts lines 17-22).
    private static readonly byte[] M724Codes =
    [
        4, 6, 9, 11, 13, 15, 18, 20, 22, 24, 27, 29, 31, 33, 36, 38, 40, 43, 45, 47,
        49, 52, 54, 56, 58, 61, 63, 65, 67, 70, 72, 74, 77, 79, 81, 83, 86, 88, 90, 92,
        95, 97, 99, 102, 104, 106, 108, 111, 113, 115, 117, 120, 122, 124, 127, 129, 131, 133, 135, 138,
        140,
    ];

    /// <summary>One row per Holtek model whose codec OpenMouse confirmed on hardware (redragon/index.ts lines 20-78).</summary>
    public static IReadOnlyDictionary<ushort, RedragonModel> Models { get; } = new Dictionary<ushort, RedragonModel>
    {
        [0xFC61] = new(0x32, DecodeM612Dpi, new MouseLimits(MinDpi: 500, MaxDpi: 8000, DpiStep: 10, PollingRates)),
        [0xFC4D] = new(0x60, DecodeM724Dpi, new MouseLimits(MinDpi: 200, MaxDpi: 12400, DpiStep: 100, PollingRates)),
    };

    public static byte[] BuildRead(ushort address, byte length)
    {
        if (length is < 1 or > MaxTransfer || address + length > MemoryEnd)
        {
            throw new ArgumentOutOfRangeException(nameof(length), length, $"Redragon read at 0x{address:X4} must be 1 to {MaxTransfer} bytes below 0x{MemoryEnd:X4}.");
        }

        byte[] report = new byte[ReportLength];
        report[0] = ReportId;
        report[1] = ReadCommand;
        report[2] = (byte)(address & 0xFF);
        report[3] = (byte)(address >> 8);
        report[LengthOffset] = length;
        return report;
    }

    /// <summary>The data of the reply to this read: [02 08 addrLo base+addrHi len 00 FA FA data]; null for any other reply.</summary>
    public static byte[]? ParseReply(byte[] response, ushort address, byte length, byte replyAddressBase)
    {
        ArgumentNullException.ThrowIfNull(response);
        bool matches = response.Length >= ReplyHeaderLength + length
            && response[0] == ReportId
            && response[1] == ReplyTag
            && response[2] == (address & 0xFF)
            && response[3] == replyAddressBase + (address >> 8)
            && response[LengthOffset] == length
            && response[6] == ReplyFill
            && response[7] == ReplyFill;
        return matches ? response[ReplyHeaderLength..(ReplyHeaderLength + length)] : null;
    }

    public static int DecodeProfile(byte profile) => profile < ProfileCount
        ? profile
        : throw new InvalidDataException($"Redragon reported profile {profile}, outside 0 to {ProfileCount - 1}.");

    public static int DecodeActiveStage(byte stage) => stage < StageCount
        ? stage
        : throw new InvalidDataException($"Redragon reported DPI stage {stage}, outside 0 to {StageCount - 1}.");

    public static int DecodePollingRate(byte code) => PollingByCode.TryGetValue(code, out int hertz)
        ? hertz
        : throw new InvalidDataException($"Redragon polling code 0x{code:X2} is unknown.");

    public static ushort ProfileBase(int profile) => ProfileBases[profile];

    public static ushort SlotAddress(int profile, int stage) => (ushort)(ProfileBases[profile] + 2 + (SlotStride * stage));

    public static ushort PollAddressOf(int profile) => (ushort)(PollAddress + (2 * profile));

    /// <summary>A stage slot [enabled, x, xRange, y, yRange] in DPI.</summary>
    public static DpiStage DecodeStage(byte[] slot, RedragonModel model) =>
        new(model.DecodeDpi(slot[1], slot[2]), model.DecodeDpi(slot[3], slot[4]));

    /// <summary>The RDCfg label of a code it writes; any other code on the linear 4000 DPI per 106 counts (m612.ts lines 99-106).</summary>
    public static int DecodeM612Dpi(byte value, byte range)
    {
        int position = range switch
        {
            0 => value - M612RangeZeroOffset,
            1 => value + M612RangeOneOffset,
            _ => -1,
        };
        bool inRange = range == 0 ? position < M612RangeOneFirstPosition : position >= M612RangeOneFirstPosition;
        if (inRange && position >= 0 && position < M612Labels.Length)
        {
            return M612Labels[position];
        }

        return RoundToTen(value * Scale(range) * 4000.0 / 106);
    }

    /// <summary>The 0xCFF table; any other code on the sensor's 400 DPI per 9 counts (m724.ts lines 43-48).</summary>
    public static int DecodeM724Dpi(byte value, byte range)
    {
        int index = Array.IndexOf(M724Codes, value);
        return index >= 0 ? (index + 2) * 100 * Scale(range) : RoundToTen(value * Scale(range) * 400.0 / 9);
    }

    private static int Scale(byte range) => range == 1 ? 2 : 1;

    // JavaScript's Math.round, which OpenMouse uses: halves go up.
    private static int RoundToTen(double dpi) => (int)Math.Round(dpi / 10, MidpointRounding.AwayFromZero) * 10;
}
