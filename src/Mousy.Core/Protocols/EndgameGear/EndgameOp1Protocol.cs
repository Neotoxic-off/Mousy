namespace Mousy.Core.Protocols.EndgameGear;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9, src/endgame-gear/op1.ts and
// src/drivers/endgame/egg-op1-hid.ts. Framing cross-checked with johanneszab/endgame-op1w re/PROTOCOL.md (commit 8b43440)
// and niansa/UnofficialEGGMouseConfig device.hpp (commit 98c48d3). Sources per field: docs/protocols/endgame-op1.md.

/// <summary>
/// The OP1 8K v2 configuration protocol: a 64-byte command on feature report 0xA1, the 1024-byte config block read back
/// on feature report 0xA0. Offsets are buffer indexes with the report byte at [0], the status at [1], the block from [16].
/// </summary>
internal static class EndgameOp1Protocol
{
    public const byte CommandReportId = 0xA1;
    public const byte ConfigReportId = 0xA0;
    public const int CommandLength = 64;
    public const int ConfigLength = 1041;
    public const ushort UsagePage = 0xFF01;
    public const ushort Usage = 0x02;
    public const byte ReadFirmware = 0x02;
    public const byte LoadConfig = 0x12;

    /// <summary>The only operations Mousy sends; store 0x11, factory reset 0x13 and every block write stay out.</summary>
    public static IReadOnlySet<byte> ReadOperations { get; } = new HashSet<byte>([ReadFirmware, LoadConfig]);

    public static IReadOnlyList<int> MotionSyncChoices { get; } = [0, 1];

    private const int StatusOffset = 1;
    private const byte StatusOk = 0x01;
    private const int OperationOffset = 1;
    private const int PollingDividerOffset = 21;
    private const int LiftOffOffset = 25;
    private const int MotionSyncOffset = 28;
    private const int StageCountOffset = 30;
    private const int FirstStageOffset = 51;
    private const int StageSize = 5;
    private const int GlassModeOffset = 127;
    private const int MinConfigLength = 131;
    private const int MaxStages = 4;
    private const int DividedRate = 8000;
    private const int FirmwarePatchOffset = 17;
    private const int FirmwareMajorOffset = 18;

    // PAW3950 on the v2 config family: 10 to 30000, steps of 10 up to 10000 and 50 above (op1.ts lines 187-198, 405-409).
    private const int MinDpi = 10;
    private const int MaxDpi = 30000;
    private const int FineStepCeiling = 10000;
    private const int FineStep = 10;
    private const int CoarseStep = 50;

    // Lift-off in tenths of a millimetre by wire index: normal 0.7 to 1.7 mm, glass mode 1 or 2 mm (op1.ts lines 104-114).
    private static readonly int[] NormalLiftOff = [7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17];
    private static readonly int[] GlassLiftOff = [10, 20];
    private static readonly int[] PollingRates = [125, 250, 500, 1000, 2000, 4000, 8000];

    // shortcut: one DPI step for the whole range (the device takes 50 above 10000); upgrade when MouseLimits takes ranges.
    public static MouseLimits Limits { get; } = new(MinDpi, MaxDpi, FineStep, PollingRates);

    public static byte[] BuildCommand(byte operation)
    {
        byte[] report = new byte[CommandLength];
        report[0] = CommandReportId;
        report[OperationOffset] = operation;
        return report;
    }

    /// <summary>A command with no argument: report 0xA1, a listed operation, zeros after it.</summary>
    public static bool IsReadCommand(ReadOnlySpan<byte> report) =>
        report.Length == CommandLength
        && report[0] == CommandReportId
        && ReadOperations.Contains(report[OperationOffset])
        && !report[(OperationOffset + 1)..].ContainsAnyExcept((byte)0);

    /// <summary>
    /// True for a complete config block: status OK, 1 to 4 stages, a polling divider of a listed rate and a valid first
    /// DPI. A busy (0x03), rejected (0x07) or stale reply is not one (egg-op1-hid.ts isValidConfig).
    /// </summary>
    public static bool IsValidConfig(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        return reply.Length >= MinConfigLength
            && reply[StatusOffset] == StatusOk
            && reply[StageCountOffset] is >= 1 and <= MaxStages
            && DecodePollingRate(reply) is not null
            && IsValidDpi(ReadUInt16(reply, FirstStageOffset + 1));
    }

    /// <summary>The enabled stages; X and Y differ when the stage's split flag is set.</summary>
    public static IReadOnlyList<DpiStage> DecodeStages(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return [.. Enumerable.Range(0, config[StageCountOffset]).Select(stage => StageAt(config, FirstStageOffset + (stage * StageSize)))];
    }

    /// <summary>Hz from the divider of 8000; null when it gives no listed rate.</summary>
    public static int? DecodePollingRate(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        int divider = config[PollingDividerOffset];
        return divider != 0 && DividedRate % divider == 0 && PollingRates.Contains(DividedRate / divider) ? DividedRate / divider : null;
    }

    /// <summary>Lift-off and Motion Sync; a lift-off index outside the current mode's list is left out.</summary>
    public static IReadOnlyList<SettingStatus> DecodeSettings(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        int[] liftOff = config[GlassModeOffset] != 0 ? GlassLiftOff : NormalLiftOff;
        int index = config[LiftOffOffset];
        List<SettingStatus> settings = [];
        if (index < liftOff.Length)
        {
            settings.Add(new SettingStatus(DeviceFeature.LiftOffDistance, liftOff[index], liftOff));
        }

        settings.Add(new SettingStatus(DeviceFeature.MotionSync, config[MotionSyncOffset] != 0 ? 1 : 0, MotionSyncChoices));
        return settings;
    }

    /// <summary>"major.patch" from the two BCD bytes of an OK reply (37 01 = 1.37); null for any other reply.</summary>
    public static string? DecodeFirmware(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        if (reply.Length <= FirmwareMajorOffset || reply[StatusOffset] != StatusOk
            || DecodeBcd(reply[FirmwarePatchOffset]) is not { } patch || DecodeBcd(reply[FirmwareMajorOffset]) is not { } major || major == 0)
        {
            return null;
        }

        return $"{major}.{patch:D2}";
    }

    private static bool IsValidDpi(int dpi) =>
        dpi is >= MinDpi and <= MaxDpi && dpi % (dpi <= FineStepCeiling ? FineStep : CoarseStep) == 0;

    private static DpiStage StageAt(byte[] config, int offset) => new(ReadUInt16(config, offset + 1), ReadUInt16(config, offset + 3));

    private static int ReadUInt16(byte[] buffer, int offset) => buffer[offset] | (buffer[offset + 1] << 8);

    private static int? DecodeBcd(byte value) => (value >> 4) <= 9 && (value & 0x0F) <= 9 ? ((value >> 4) * 10) + (value & 0x0F) : null;
}
