namespace Mousy.Core.Protocols.Vaxee;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9, src/vaxee/index.ts and src/drivers/vaxee/hid.ts.
// Command meanings: VAXEE Control Center 3.6 api/api.js. Sources per command: docs/protocols/vaxee.md.

/// <summary>One read command: its id and the data length the request announces and the reply must carry.</summary>
internal readonly record struct VaxeeRead(byte Code, byte Length);

internal static class VaxeeProtocol
{
    public const byte ReportId = 0x0E;

    // Report ID, then 63 bytes: A5, command, type, length, data.
    public const int ReportLength = 64;
    public const ushort UsagePage = 0xFF05;
    public const ushort Usage = 0x01;
    public const int DpiStageCount = 4;

    public const int HeaderOffset = 1;
    public const int CodeOffset = 2;
    public const int TypeOffset = 3;
    public const byte Header = 0xA5;
    public const byte ReadType = 0x01;
    private const int LengthOffset = 4;
    private const int DataOffset = 5;
    private const int BatteryStepPercent = 5;
    private const int MaxBatterySteps = 20;

    public static readonly VaxeeRead ReadFirmware = new(0x01, 2);
    public static readonly VaxeeRead ReadActiveDpiStage = new(0x02, 1);

    // Request data: the 1-based stage; reply data: stage, then DPI as u16 little-endian.
    public static readonly VaxeeRead ReadDpiValue = new(0x04, 3);
    public static readonly VaxeeRead ReadDebounce = new(0x05, 1);
    public static readonly VaxeeRead ReadPollingRate = new(0x07, 1);
    public static readonly VaxeeRead ReadTrackingOneByte = new(0x08, 1);
    public static readonly VaxeeRead ReadTrackingTwoBytes = new(0x08, 2);
    public static readonly VaxeeRead ReadMouseProductId = new(0x0A, 2);
    public static readonly VaxeeRead ReadBattery = new(0x0B, 1);
    public static readonly VaxeeRead ReadCharging = new(0x10, 1);

    /// <summary>The only commands Mousy sends; 0x17 (factory reset) and every write stay out.</summary>
    public static IReadOnlySet<byte> ReadCodes { get; } = new HashSet<byte>(
        [ReadFirmware.Code, ReadActiveDpiStage.Code, ReadDpiValue.Code, ReadDebounce.Code, ReadPollingRate.Code,
            ReadTrackingOneByte.Code, ReadMouseProductId.Code, ReadBattery.Code, ReadCharging.Code]);

    // Click latency in ms by index 1 to 5 (hid.ts line 13), and the choices in display order.
    private static readonly int[] DebounceByIndex = [2, 3, 4, 8, 0];
    public static readonly int[] DebounceChoices = [0, 2, 3, 4, 8];
    public static readonly int[] OffOn = [0, 1];

    // Polling code 1 to 5 (api.js "Report Rate"); 8000 is marked reserved there.
    private static readonly int[] PollingByCode = [0, 500, 1000, 2000, 4000, 8000];

    // Per USB id, from hid.ts lines 14 and 64-67: the receivers that take more than 1000 Hz, and the 3954 generation
    // that reports tracking as two bytes.
    private static readonly HashSet<ushort> FastReceivers = [0x1002, 0x2001, 0x2002];
    private static readonly HashSet<ushort> TwoByteTracking = [0x2002, 0x1014, 0x1015];

    public static MouseLimits LimitsOf(ushort productId) =>
        new(MinDpi: 100, MaxDpi: 26000, DpiStep: 50, FastReceivers.Contains(productId) ? [500, 1000, 2000, 4000] : [500, 1000]);

    public static VaxeeRead TrackingReadOf(ushort productId) =>
        TwoByteTracking.Contains(productId) ? ReadTrackingTwoBytes : ReadTrackingOneByte;

    public static byte[] BuildRequest(VaxeeRead read, ReadOnlySpan<byte> args)
    {
        if (args.Length > read.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(args), args.Length, $"VAXEE command 0x{read.Code:X2} takes at most {read.Length} data bytes.");
        }

        byte[] report = new byte[ReportLength];
        report[0] = ReportId;
        report[HeaderOffset] = Header;
        report[CodeOffset] = read.Code;
        report[TypeOffset] = ReadType;
        report[LengthOffset] = read.Length;
        args.CopyTo(report.AsSpan(DataOffset));
        return report;
    }

    /// <summary>
    /// The data of a read reply to this command, or null when the reply is for another command, too short, or does not
    /// echo the request data first (the receiver may still be answering an earlier request).
    /// </summary>
    public static byte[]? ParseReply(byte[] response, VaxeeRead read, ReadOnlySpan<byte> args)
    {
        ArgumentNullException.ThrowIfNull(response);
        if (response.Length < DataOffset || response[0] != ReportId || response[HeaderOffset] != Header
            || response[CodeOffset] != read.Code || response[TypeOffset] != ReadType)
        {
            return null;
        }

        int length = response[LengthOffset];
        if (length < read.Length || response.Length < DataOffset + length)
        {
            return null;
        }

        byte[] data = response[DataOffset..(DataOffset + length)];
        return data.AsSpan().StartsWith(args) ? data : null;
    }

    /// <summary>0-based index of the active stage; the wire counts 1 to 4.</summary>
    public static int DecodeActiveDpiStage(byte[] data) => data[0] is >= 1 and <= DpiStageCount
        ? data[0] - 1
        : throw new InvalidDataException($"VAXEE reported DPI stage {data[0]}, outside 1 to {DpiStageCount}.");

    public static int DecodeDpi(byte[] data) => data[1] | (data[2] << 8);

    public static int DecodePollingRate(byte[] data) => data[0] is >= 1 and <= 5
        ? PollingByCode[data[0]]
        : throw new InvalidDataException($"VAXEE polling rate code 0x{data[0]:X2} is unknown.");

    /// <summary>Click latency in ms; null for an index outside 1 to 5.</summary>
    public static int? DecodeDebounce(byte[] data) => data[0] is >= 1 and <= 5 ? DebounceByIndex[data[0] - 1] : null;

    /// <summary>
    /// Motion Sync 0 or 1; null for an unknown code. One byte: 1 to 4 = gaming/standard, Motion Sync on for 3 and 4.
    /// Two bytes: tracking mode, then Motion Sync.
    /// </summary>
    public static int? DecodeMotionSync(byte[] data, VaxeeRead read)
    {
        if (read == ReadTrackingTwoBytes)
        {
            return data[1] <= 1 ? data[1] : null;
        }

        return data[0] switch
        {
            1 or 2 => 0,
            3 or 4 => 1,
            _ => null,
        };
    }

    public static BatteryStatus DecodeBattery(byte[] steps, byte[]? charging) =>
        new(steps[0] <= MaxBatterySteps ? steps[0] * BatteryStepPercent : null, charging?[0] == 1);

    public static string DecodeFirmware(byte[] data) => $"{data[0] | (data[1] << 8):X4}";

    public static ushort DecodeProductId(byte[] data) => (ushort)(data[0] | (data[1] << 8));
}
