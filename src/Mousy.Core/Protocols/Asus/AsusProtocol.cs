namespace Mousy.Core.Protocols.Asus;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9: src/asus/index.ts (settings-block layout, reads,
// decoders; its libratbag parts are MIT, Copyright (C) 2021 Kyoken) and src/drivers/asus/hid.ts (reply matching, what a
// status read sends), cross-checked with libratbag src/asus.c (MIT) commit f77322f. Sources: docs/protocols/asus.md.

/// <summary>
/// What differs between ASUS mice: the DPI stage count (it shifts the rate, debounce and snapping fields), the DPI unit
/// of the wire value, and which optional reads the model answers. Connection is the catalog's link label.
/// </summary>
internal sealed record AsusModel(ushort ProductId, string Name, string Connection, int DpiStageCount, int DpiUnit, MouseLimits Limits)
{
    /// <summary>DPI is read from the 12 04 02 X/Y block instead of 12 04 00.</summary>
    public bool HasSeparateXyDpi { get; init; }

    public bool HasDebounce { get; init; } = true;

    /// <summary>12 07 answers the battery.</summary>
    public bool HasBattery { get; init; }

    /// <summary>12 07 also carries the sleep timeout (Gear Link's power page).</summary>
    public bool HasPowerSettings { get; init; }

    /// <summary>12 00 bytes 14-16 carry the mouse firmware as BCD.</summary>
    public bool HasFirmwareInProfile { get; init; }
}

/// <summary>One read: its three request bytes and how many of them the reply echoes.</summary>
internal sealed record AsusRead(byte[] Command, int EchoLength);

internal static class AsusProtocol
{
    public const ushort UsagePage = 0xFF01;

    // ASUS sends 64 bytes on report 0; Windows adds the report id byte, so both directions are 65 bytes long.
    public const int ReportLength = 65;

    private const int ReportIdLength = 1;
    private const int DpiOffset = 4;
    private const int RateField = 0;
    private const int DebounceField = 1;
    private const int SnappingField = 2;
    private const int PollingMask = 0x07;
    private const int MaxDebounceCode = 7;
    private const int BatteryPercentOffset = 4;
    private const int SleepOffset = 5;
    private const int ChargingOffset = 9;
    private const int ActiveStageOffset = 11;
    private const int FirmwareOffset = 14;
    private const byte SleepNever = 0xFF;
    private const int SecondsPerMinute = 60;

    public static readonly AsusRead Settings = new([0x12, 0x04, 0x00], 3);
    public static readonly AsusRead SeparateXyDpi = new([0x12, 0x04, 0x02], 3);
    public static readonly AsusRead Profile = new([0x12, 0x00, 0x00], 3);
    public static readonly AsusRead Power = new([0x12, 0x07, 0x00], 2);

    /// <summary>Every request Mousy sends; no other command is ever built.</summary>
    public static readonly IReadOnlyList<AsusRead> Reads = [Settings, SeparateXyDpi, Profile, Power];

    /// <summary>Wire value is the index (index.ts line 42).</summary>
    public static readonly int[] PollingRates = [125, 250, 500, 1000, 2000, 4000, 8000];

    /// <summary>Wire value n is 4n + 4 ms (libratbag asus.c line 81).</summary>
    public static readonly int[] DebounceChoices = [4, 8, 12, 16, 20, 24, 28, 32];

    public static readonly int[] OffOn = [0, 1];

    /// <summary>Seconds, 0 = never; wire codes 0-4 then 0xFF (index.ts lines 79-82).</summary>
    public static readonly int[] SleepChoices = [0, 60, 120, 180, 300, 600];

    private static readonly int[] SleepMinutes = [1, 2, 3, 5, 10];

    public static byte[] BuildRequest(AsusRead read)
    {
        ArgumentNullException.ThrowIfNull(read);
        byte[] report = new byte[ReportLength];
        read.Command.CopyTo(report, ReportIdLength);
        return report;
    }

    /// <summary>The 64-byte payload when the report echoes the read; null otherwise.</summary>
    public static byte[]? ParseReply(byte[] report, AsusRead read)
    {
        ArgumentNullException.ThrowIfNull(report);
        ArgumentNullException.ThrowIfNull(read);
        bool echoes = report.Length == ReportLength
            && report[0] == 0
            && report.AsSpan(ReportIdLength, read.EchoLength).SequenceEqual(read.Command.AsSpan(0, read.EchoLength));
        return echoes ? report[ReportIdLength..] : null;
    }

    /// <summary>FF AA: the mouse is asleep, out of range or refused the request (hid.ts lines 127-128, 272-275).</summary>
    public static bool IsAsleep(byte[] report)
    {
        ArgumentNullException.ThrowIfNull(report);
        return report.Length == ReportLength && report[0] == 0 && report[1] == 0xFF && report[2] == 0xAA;
    }

    /// <summary>From the 12 04 02 block when the model has one (four bytes X, Y per stage), else 12 04 00 (X = Y).</summary>
    public static IReadOnlyList<DpiStage> DecodeDpiStages(AsusModel model, byte[] settings, byte[]? separateXy)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(settings);
        return [.. Enumerable.Range(0, model.DpiStageCount).Select(stage => separateXy is null
            ? new DpiStage(Dpi(model, settings, DpiOffset + (stage * 2)), Dpi(model, settings, DpiOffset + (stage * 2)))
            : new DpiStage(Dpi(model, separateXy, DpiOffset + (stage * 4)), Dpi(model, separateXy, DpiOffset + (stage * 4) + 2)))];
    }

    /// <summary>The low three bits index the rate; newer firmware keeps a booster value in the high nibble (index.ts lines 358-364).</summary>
    public static int DecodePollingRate(AsusModel model, byte[] settings)
    {
        int code = Field(model, settings, RateField) & PollingMask;
        return code < PollingRates.Length ? PollingRates[code] : throw new InvalidDataException($"ASUS settings block holds unknown polling code {code}.");
    }

    /// <summary>Debounce, angle snapping and sleep timeout; a field the model lacks or a value out of range is left out.</summary>
    public static IReadOnlyList<SettingStatus> DecodeSettings(AsusModel model, byte[] settings, byte[]? power)
    {
        ArgumentNullException.ThrowIfNull(model);
        List<SettingStatus> decoded = [];
        int debounce = Field(model, settings, DebounceField);
        if (model.HasDebounce && debounce <= MaxDebounceCode)
        {
            decoded.Add(new SettingStatus(DeviceFeature.Debounce, DebounceChoices[debounce], DebounceChoices));
        }

        decoded.Add(new SettingStatus(DeviceFeature.AngleSnapping, Field(model, settings, SnappingField) == 1 ? 1 : 0, OffOn));
        if (model.HasPowerSettings && power is not null && SleepSeconds(power[SleepOffset]) is { } seconds)
        {
            decoded.Add(new SettingStatus(DeviceFeature.SleepTimeout, seconds, SleepChoices));
        }

        return decoded;
    }

    /// <summary>Zero-based; byte 11 of 12 00 holds the stage plus one (index.ts lines 410-416).</summary>
    public static int DecodeActiveStage(AsusModel model, byte[] profile)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(profile);
        int stage = profile[ActiveStageOffset];
        return stage >= 1 && stage <= model.DpiStageCount
            ? stage - 1
            : throw new InvalidDataException($"ASUS profile reply names DPI stage {stage}, outside 1-{model.DpiStageCount}.");
    }

    /// <summary>A zero percent means the mouse is asleep, so it reads as unknown (hid.ts lines 888-889).</summary>
    public static BatteryStatus DecodeBattery(byte[] power)
    {
        ArgumentNullException.ThrowIfNull(power);
        int percent = power[BatteryPercentOffset];
        return new BatteryStatus(percent is > 0 and <= 100 ? percent : null, power[ChargingOffset] > 0);
    }

    /// <summary>Bytes 14-16 as BCD patch, minor, major: 15 00 01 is 1.00.15; null when not BCD or all zero (index.ts lines 393-408).</summary>
    public static string? DecodeFirmware(byte[] profile)
    {
        ArgumentNullException.ThrowIfNull(profile);
        byte patch = profile[FirmwareOffset];
        byte minor = profile[FirmwareOffset + 1];
        byte major = profile[FirmwareOffset + 2];
        bool isBcd = IsBcd(patch) && IsBcd(minor) && IsBcd(major);
        return isBcd && (patch | minor | major) != 0 ? $"{major:x}.{minor:x2}.{patch:x2}" : null;
    }

    // Wire value v is (v + 1) DPI units (index.ts lines 328-330; libratbag asus.c lines 351-404).
    private static int Dpi(AsusModel model, byte[] block, int offset) => ((block[offset] | (block[offset + 1] << 8)) + 1) * model.DpiUnit;

    // Rate, debounce and snapping are 16-bit fields right after the DPI stages (index.ts lines 285-305).
    private static int Field(AsusModel model, byte[] settings, int field)
    {
        ArgumentNullException.ThrowIfNull(model);
        ArgumentNullException.ThrowIfNull(settings);
        return settings[DpiOffset + (model.DpiStageCount * 2) + (field * 2)];
    }

    private static int? SleepSeconds(byte code) => code == SleepNever ? 0
        : code < SleepMinutes.Length ? SleepMinutes[code] * SecondsPerMinute
        : null;

    private static bool IsBcd(byte value) => value >> 4 <= 9 && (value & 0x0F) <= 9;
}
