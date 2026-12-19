namespace Mousy.Core.Protocols.Glorious;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9, src/glorious-sinowealth/index.ts and
// src/drivers/glorious/sinowealth-hid.ts. Facts cross-checked with libratbag src/driver-sinowealth.c (MIT, commit f77322f)
// and OpenRGB SinowealthControllerDetect.cpp (commit b387c49). Sources per field: docs/protocols/glorious-sinowealth.md.

/// <summary>One sensor id of the config block: its top DPI, and whether it stores dpi / 100 - 1 instead of dpi / 100.</summary>
internal readonly record struct GloriousSensor(int MaxDpi, bool OffsetByOne);

/// <summary>
/// The SinoWealth mouse protocol: a 6-byte command on feature report 5 selects what report 5 (short answers) or report 4
/// (the settings block) answers. Offsets are buffer indexes with the report id at [0].
/// </summary>
internal static class GloriousSinowealthProtocol
{
    public const byte CommandReportId = 0x05;
    public const byte ConfigReportId = 0x04;
    public const int CommandLength = 6;
    public const int MinConfigLength = 123;
    public const ushort UsagePage = 0xFF00;
    public const byte ReadFirmware = 0x01;
    public const byte GetConfig = 0x11;
    public const byte ReadDebounce = 0x1A;

    /// <summary>The only commands Mousy sends, always with a zero argument; 0x1A with an argument writes debounce.</summary>
    public static IReadOnlySet<byte> ReadCommands { get; } = new HashSet<byte>([ReadFirmware, GetConfig, ReadDebounce]);

    // Debounce is stored as ms / 2; the vendor software offers 4 to 16 ms (index.ts lines 103-104).
    public static IReadOnlyList<int> DebounceChoices { get; } = [4, 6, 8, 10, 12, 14, 16];

    private const int CommandOffset = 1;
    private const int ArgumentOffset = 2;
    private const int FirmwareLength = 4;
    private const int SensorOffset = 0x09;
    private const int PollingOffset = 0x0A;
    private const int StagesOffset = 0x0B;
    private const int DisabledOffset = 0x0C;
    private const int DpiOffset = 0x0D;
    private const int SlotCount = 8;
    private const int XyIndependentFlag = 0x80;
    private const int DpiStep = 100;

    // The vendor software goes no lower than 400 DPI, though the sensor accepts 100 (index.ts lines 92-93).
    private const int MinDpi = 400;

    // Polling code 1 to 4 in the low nibble (index.ts lines 95-101).
    private static readonly int[] PollingRates = [125, 250, 500, 1000];

    // Sensor ids at [9] (libratbag driver-sinowealth.c lines 163-169, OM index.ts lines 106-112).
    private static readonly Dictionary<byte, GloriousSensor> Sensors = new()
    {
        [0x06] = new(12000, OffsetByOne: true),
        [0x08] = new(7200, OffsetByOne: false),
        [0x0E] = new(10200, OffsetByOne: true),
        [0x0F] = new(16000, OffsetByOne: false),
    };

    public static byte[] BuildCommand(byte command) => [CommandReportId, command, 0, 0, 0, 0];

    /// <summary>A listed command on report 5 with every argument byte zero.</summary>
    public static bool IsReadCommand(ReadOnlySpan<byte> report) =>
        report.Length == CommandLength
        && report[0] == CommandReportId
        && ReadCommands.Contains(report[CommandOffset])
        && !report[ArgumentOffset..].ContainsAnyExcept((byte)0);

    /// <summary>A settings block answering 0x11: report 4, the command echoed, at least 123 bytes, a known polling code.</summary>
    public static bool IsValidConfig(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        return reply.Length >= MinConfigLength
            && reply[0] == ConfigReportId
            && reply[CommandOffset] == GetConfig
            && (reply[PollingOffset] & 0x0F) is >= 1 and <= 4;
    }

    public static int DecodePollingRate(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return PollingRates[(config[PollingOffset] & 0x0F) - 1];
    }

    /// <summary>The enabled slots in order; X and Y differ only on a block with independent axes.</summary>
    public static IReadOnlyList<DpiStage> DecodeStages(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        GloriousSensor sensor = SensorOf(config);
        bool independent = (config[PollingOffset] & XyIndependentFlag) != 0;
        int slotSize = independent ? 2 : 1;
        List<DpiStage> stages = [];
        for (int slot = 0; slot < SlotCount; slot++)
        {
            if ((config[DisabledOffset] & (1 << slot)) != 0)
            {
                continue;
            }

            int offset = DpiOffset + (slot * slotSize);
            int x = ToDpi(sensor, config[offset]);
            stages.Add(new DpiStage(x, independent ? ToDpi(sensor, config[offset + 1]) : x));
        }

        return stages;
    }

    /// <summary>0-based index among the enabled stages; the high nibble counts from 1.</summary>
    public static int DecodeActiveStage(byte[] config, int stageCount)
    {
        ArgumentNullException.ThrowIfNull(config);
        int active = (config[StagesOffset] >> 4) - 1;
        return active >= 0 && active < stageCount
            ? active
            : throw new InvalidDataException($"Glorious reported active DPI stage {active + 1}, outside 1 to {stageCount}.");
    }

    public static MouseLimits LimitsOf(byte[] config)
    {
        ArgumentNullException.ThrowIfNull(config);
        return new MouseLimits(MinDpi, SensorOf(config).MaxDpi, DpiStep, PollingRates);
    }

    /// <summary>The 4 ASCII characters after the echoed command (1009 on the Model O Eternal); null for any other reply.</summary>
    public static string? DecodeFirmware(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        if (!IsAnswerTo(reply, ReadFirmware) || reply.Length < ArgumentOffset + FirmwareLength)
        {
            return null;
        }

        ReadOnlySpan<byte> version = reply.AsSpan(ArgumentOffset, FirmwareLength);
        return version.ContainsAnyExceptInRange((byte)0x21, (byte)0x7E) ? null : System.Text.Encoding.ASCII.GetString(version);
    }

    /// <summary>Milliseconds (stored / 2); null for another command or a value outside 4 to 16 ms.</summary>
    public static int? DecodeDebounce(byte[] reply)
    {
        ArgumentNullException.ThrowIfNull(reply);
        if (!IsAnswerTo(reply, ReadDebounce) || reply.Length <= ArgumentOffset)
        {
            return null;
        }

        int milliseconds = reply[ArgumentOffset] * 2;
        return DebounceChoices.Contains(milliseconds) ? milliseconds : null;
    }

    private static bool IsAnswerTo(byte[] reply, byte command) =>
        reply.Length > CommandOffset && reply[0] == CommandReportId && reply[CommandOffset] == command;

    private static GloriousSensor SensorOf(byte[] config) => Sensors.TryGetValue(config[SensorOffset], out GloriousSensor sensor)
        ? sensor
        : throw new InvalidDataException($"Glorious reported sensor 0x{config[SensorOffset]:X2}, which has no known DPI encoding.");

    private static int ToDpi(GloriousSensor sensor, byte raw) => (raw + (sensor.OffsetByOne ? 1 : 0)) * DpiStep;
}
