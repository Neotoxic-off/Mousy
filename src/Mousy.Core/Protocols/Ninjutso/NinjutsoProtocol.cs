namespace Mousy.Core.Protocols.Ninjutso;

// Ported from OpenMouse mouse-protocol (AGPL-3.0) commit 69cc6b9, src/ninjutso/index.ts and src/drivers/ninjutso/hid.ts
// (legacy Sora V2 path). Requests and reply checks cross-checked with the NinjaForce WebHID panel (www.ninjaforce.co,
// read 2026-12-19, _nuxt/YfBuKAA-.js and CF1K2IOL.js). Sources per field: docs/protocols/ninjutso.md.

/// <summary>
/// The Sora V2 (vendor 0x1915) protocol: 31-byte commands on feature report 5, the settings block read on feature
/// report 4 (73 bytes on the compact firmware, 703 otherwise). Offsets are buffer indexes with the report id at [0].
/// </summary>
internal static class NinjutsoProtocol
{
    public const byte CommandReportId = 5;
    public const byte SettingsReportId = 4;
    public const int CommandLength = 32;
    public const int CompactSettingsLength = 74;
    public const int FullSettingsLength = 704;
    public const byte ReadProfile = 13;
    public const byte ReadFirmware = 9;
    public const byte ReadPairedProductId = 40;
    public const byte ReadSettings = 38;

    /// <summary>Firmware selector: the mouse behind a receiver answers 0; a cabled mouse or the receiver itself answers 4.</summary>
    public const byte RelayedMouse = 0;
    public const byte LocalDevice = 4;

    public static IReadOnlyList<int> MotionSyncChoices { get; } = [0, 1];

    private const int EchoOffset = 1;
    private const int ValueOffset = 9;
    private const int ProfileOffset = 6;
    private const byte FirmwareMarker = 0xAE;
    private const int FirmwareMarkerOffset = 12;
    private const int MaxBatteryPercent = 100;
    private const int MaxStages = 4;
    private const int DpiUnit = 50;

    // Settings data offsets, counted from byte 9 of the reply (hid.ts readLegacyStatus, YfBuKAA-.js).
    private const int BatteryOffset = ValueOffset + 7;
    private const int ChargingOffset = ValueOffset + 8;
    private const int StageCountOffset = ValueOffset + 11;
    private const int FirstStageOffset = ValueOffset + 12;
    private const int ActiveStageOffset = ValueOffset + 20;
    private const int MotionSyncOffset = ValueOffset + 23;
    private const int PollingCodeOffset = ValueOffset + 24;

    private static readonly int[] PollingRates = [1000, 2000, 4000, 8000];

    // Each request's fixed head after the report id: command, 0, 0, 1, 0, profile, then one argument byte.
    private static readonly byte[] ProfileHead = [CommandReportId, ReadProfile, 0, 0, 1, 0, 0, 22];
    private static readonly byte[] PairedProductIdHead = [CommandReportId, ReadPairedProductId, 0, 0, 1, 0, 0, 2];

    public static MouseLimits LimitsOf(bool isFastReceiver) => new(DpiUnit, 30000, DpiUnit, isFastReceiver ? PollingRates : [1000]);

    public static byte[] BuildProfileRequest() => Padded(ProfileHead, CommandLength);

    public static byte[] BuildPairedProductIdRequest() => Padded(PairedProductIdHead, CommandLength);

    public static byte[] BuildFirmwareRequest(byte selector) =>
        Padded([CommandReportId, ReadFirmware, 0, 0, 1, 0, 0, selector], CommandLength);

    public static byte[] BuildSettingsRequest(byte profile, int length) =>
        Padded([SettingsReportId, ReadSettings, 0, 0, 1, 0, profile], length);

    /// <summary>One of the four reads above, byte for byte; any other report is not a read.</summary>
    public static bool IsReadRequest(ReadOnlySpan<byte> report)
    {
        if (report.Length == CommandLength && report[0] == CommandReportId)
        {
            return report.SequenceEqual(BuildProfileRequest())
                || report.SequenceEqual(BuildPairedProductIdRequest())
                || report.SequenceEqual(BuildFirmwareRequest(RelayedMouse))
                || report.SequenceEqual(BuildFirmwareRequest(LocalDevice));
        }

        return report.Length is CompactSettingsLength or FullSettingsLength
            && report[ProfileOffset] != 0
            && report.SequenceEqual(BuildSettingsRequest(report[ProfileOffset], report.Length));
    }

    /// <summary>The active profile from an echoed reply; null when the reply is for another command or reports none.</summary>
    public static byte? DecodeProfile(byte[] reply) => IsEcho(reply, ReadProfile) && reply[ValueOffset] != 0 ? reply[ValueOffset] : null;

    /// <summary>The 4 version bytes as 8 hex digits, most significant first (AE 01 0F 03); null unless the reply carries them.</summary>
    public static string? DecodeFirmware(byte[] reply) =>
        IsEcho(reply, ReadFirmware) && reply.Length > FirmwareMarkerOffset && reply[FirmwareMarkerOffset] == FirmwareMarker
            ? Convert.ToHexString([reply[12], reply[11], reply[10], reply[9]])
            : null;

    public static ushort? DecodePairedProductId(byte[] reply)
    {
        if (!IsEcho(reply, ReadPairedProductId) || reply.Length <= ValueOffset + 1)
        {
            return null;
        }

        ushort productId = (ushort)(reply[ValueOffset] | (reply[ValueOffset + 1] << 8));
        return productId == 0 ? null : productId;
    }

    /// <summary>
    /// True for an echoed settings block of the expected length whose little-endian checksum, after the summed bytes,
    /// matches (YfBuKAA-.js: sum of bytes 0 to length - 4, stored at length - 2).
    /// </summary>
    public static bool IsValidSettings(byte[] reply, int length)
    {
        ArgumentNullException.ThrowIfNull(reply);
        if (reply.Length < length || reply[EchoOffset] != ReadSettings)
        {
            return false;
        }

        int sum = 0;
        foreach (byte value in reply.AsSpan(0, length - 3))
        {
            sum += value;
        }

        return sum == (reply[length - 2] | (reply[length - 1] << 8));
    }

    public static IReadOnlyList<DpiStage> DecodeStages(byte[] settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        int count = Math.Clamp((int)settings[StageCountOffset], 1, MaxStages);
        return [.. Enumerable.Range(0, count).Select(stage => DecodeDpi(settings, FirstStageOffset + (stage * 2))).Select(dpi => new DpiStage(dpi, dpi))];
    }

    /// <summary>0-based; a stage past the enabled ones falls back to the last, as OpenMouse does.</summary>
    public static int DecodeActiveStage(byte[] settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return Math.Min((int)settings[ActiveStageOffset], DecodeStages(settings).Count - 1);
    }

    /// <summary>Only the 8K receivers report a rate code; every other link runs at 1000 Hz.</summary>
    public static int DecodePollingRate(byte[] settings, bool isFastReceiver)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return isFastReceiver && settings[PollingCodeOffset] < PollingRates.Length ? PollingRates[settings[PollingCodeOffset]] : 1000;
    }

    /// <summary>NinjaForce shows a cabled mouse as charging; a receiver reports the flag.</summary>
    public static BatteryStatus DecodeBattery(byte[] settings, bool isReceiver)
    {
        ArgumentNullException.ThrowIfNull(settings);
        int percent = settings[BatteryOffset];
        return new BatteryStatus(percent <= MaxBatteryPercent ? percent : null, !isReceiver || settings[ChargingOffset] == 1);
    }

    public static SettingStatus DecodeMotionSync(byte[] settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new SettingStatus(DeviceFeature.MotionSync, settings[MotionSyncOffset] == 1 ? 1 : 0, MotionSyncChoices);
    }

    private static int DecodeDpi(byte[] settings, int offset) => ((settings[offset] | (settings[offset + 1] << 8)) + 1) * DpiUnit;

    private static bool IsEcho(byte[] reply, byte command)
    {
        ArgumentNullException.ThrowIfNull(reply);
        return reply.Length > ValueOffset + 1 && reply[0] == CommandReportId && reply[EchoOffset] == command;
    }

    private static byte[] Padded(byte[] head, int length)
    {
        byte[] report = new byte[length];
        head.CopyTo(report, 0);
        return report;
    }
}
