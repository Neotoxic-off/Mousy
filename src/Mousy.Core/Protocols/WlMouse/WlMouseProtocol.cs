using System.Buffers.Binary;
using System.Text;

namespace Mousy.Core.Protocols.WlMouse;

// Ported from OpenMouse mouse-protocol (AGPL-3.0), src/drivers/wlmouse/hid.ts and codec.ts.
// Byte layouts and sources: docs/protocols/wlmouse.md.

internal enum ReplyStatus
{
    Ok,
    Unsupported,
    Pending,
}

internal readonly record struct Command(byte Target, byte Page, byte Code, byte Length);

internal sealed record Reply(ReplyStatus Status, byte[] Payload);

/// <summary>
/// One setting: its read and write commands, the values Mousy writes, and the value codec. PerProfile settings
/// put the active profile before the value and get it echoed in payload[0]; receiver settings have no profile byte.
/// </summary>
internal sealed record WlMouseSetting(
    DeviceFeature Feature,
    Command Read,
    Command Write,
    IReadOnlyList<int> Choices,
    Func<byte[], int> Decode,
    Func<int, byte[]> Encode)
{
    public bool PerProfile => Read.Target == WlMouseProtocol.MouseTarget;

    public bool IsReceiverSetting => Read.Target == WlMouseProtocol.ReceiverTarget;

    /// <summary>Bytes after the profile in the read request.</summary>
    public byte[] ReadArgs { get; init; } = [];
}

internal static class WlMouseProtocol
{
    public const byte ReportId = 0x00;
    public const int ReportLength = 65;

    // Frame offsets, report ID included.
    public const int TargetOffset = 3;
    public const int LengthOffset = 4;
    public const int PageOffset = 5;
    public const int CodeOffset = 6;
    public const int ArgsOffset = 7;

    private const int ReplyHeaderLength = 6;
    private const byte StatusOk = 0xA1;
    private const byte StatusOkAlternate = 0x02;
    private const byte StatusUnsupported = 0xA2;
    private const int MaxBatteryPercent = 100;
    private const int MaxDpiStages = 6;
    private const int DpiStageBytes = 4;

    public const byte ReceiverTarget = 0x00;
    public const byte PairingTarget = 0x01;
    public const byte MouseTarget = 0x02;

    private const byte DevicePage = 0x00;
    private const byte SensorPage = 0x01;
    private const byte ButtonsPage = 0x03;
    private const byte ScreenPage = 0x05;
    private const int SleepNeverOnWire = 0xFFFF;
    private const int SleepDisabledFrom = 0xFF00;

    public static readonly Command ReadReceiverFirmware = new(ReceiverTarget, 0x00, 0x81, 0x10);

    // Asks the receiver which mouse it is paired with; argument 02 as in OpenMouse hid.ts:139.
    public static readonly Command ReadPairedProduct = new(PairingTarget, 0x00, 0x8B, 0x06);
    public static readonly byte[] ReadPairedProductArgs = [0x02];
    public static readonly Command ReadFirmware = new(MouseTarget, 0x00, 0x81, 0x10);
    public static readonly Command ReadBattery = new(MouseTarget, 0x00, 0x83, 0x02);
    public static readonly Command ReadActiveProfile = new(MouseTarget, 0x00, 0x85, 0x01);
    public static readonly Command ReadPollingRate = new(MouseTarget, 0x01, 0x80, 0x02);
    public static readonly Command ReadDpiStages = new(MouseTarget, 0x01, 0x81, 0x0A);
    public static readonly Command ReadActiveDpiStage = new(MouseTarget, 0x01, 0x82, 0x02);
    public static readonly Command WritePollingRate = new(MouseTarget, 0x01, 0x00, 0x02);
    public static readonly Command WriteActiveDpiStage = new(MouseTarget, 0x01, 0x02, 0x02);

    // The length byte is the argument count, so the driver sets it per request (2 + 4 bytes per stage).
    public static readonly Command WriteDpiStages = new(MouseTarget, 0x01, 0x01, 0x00);

    // Onboard profiles, section 4.3. The name write's length is set per request (profile, byte count, name).
    public const int MaxProfiles = 8;
    public const int MaxProfileNameBytes = 56;
    public static readonly Command ReadProfileCount = new(MouseTarget, DevicePage, 0x86, 0x01);
    public static readonly Command WriteActiveProfile = new(MouseTarget, DevicePage, 0x05, 0x01);
    public static readonly Command ReadProfileName = new(MouseTarget, DevicePage, 0x8E, 0x3A);
    public static readonly Command WriteProfileName = new(MouseTarget, DevicePage, 0x0E, 0x00);

    // Button mapping, section 4.10. The read sends profile, button, then 00 FF 0A as the vendor app does (hid.ts:179-180).
    public static readonly Command ReadButtonAction = new(MouseTarget, ButtonsPage, 0x80, 0x0F);
    public static readonly byte[] ReadButtonActionTail = [0x00, 0xFF, 0x0A];
    public static readonly Command WriteButtonAction = new(MouseTarget, ButtonsPage, 0x00, 0x00);

    // WLMOUSE's 8K links; a model with other limits has its row in DeviceCatalog.Compx.cs (the 1K receiver 0xA882 among them).
    public static readonly MouseLimits Limits = new(MinDpi: 50, MaxDpi: 30000, DpiStep: 50, [125, 250, 500, 1000, 2000, 4000, 8000]);

    private static readonly int[] OffOn = [0, 1];

    // Lift-off presets of the non-V2 models (hid.ts:107-111), in tenths of a millimetre.
    private static readonly int[] LiftOffPresets = [7, 10, 20];

    // The vendor UI's options (hid.ts:232); 0 means never.
    private static readonly int[] SleepChoices = [30, 60, 120, 300, 600, 1800, 0];

    /// <summary>Every setting Mousy reads, in display order. docs/protocols/wlmouse.md sections 4.6 to 4.9.</summary>
    public static IReadOnlyList<WlMouseSetting> Settings { get; } =
    [
        new(
            DeviceFeature.LiftOffDistance,
            new(MouseTarget, SensorPage, 0x88, 0x03),
            new(MouseTarget, SensorPage, 0x08, 0x02),
            LiftOffPresets,
            payload => DecodeLiftOff(ByteAt(payload, 1)),
            value => [EncodeLiftOff(value)]),
        new(
            DeviceFeature.Debounce,
            new(MouseTarget, DevicePage, 0x88, 0x02),
            new(MouseTarget, DevicePage, 0x08, 0x02),
            [.. Enumerable.Range(0, 16)],
            payload => ByteAt(payload, 1),
            value => [(byte)value]),
        Toggle(DeviceFeature.MotionSync, SensorPage, 0x09),
        Toggle(DeviceFeature.AngleSnapping, SensorPage, 0x04),
        Toggle(DeviceFeature.RippleControl, SensorPage, 0x0A),
        Toggle(DeviceFeature.HyperMode, SensorPage, 0x0B),

        // Turbo needs hyper mode on, or it can read back off (hid.ts:648-654).
        Toggle(DeviceFeature.TurboMode, SensorPage, 0x13),
        new(
            DeviceFeature.AngleTuning,
            new(MouseTarget, SensorPage, 0x94, 0x02),
            new(MouseTarget, SensorPage, 0x14, 0x02),
            [.. Enumerable.Range(-30, 61)],
            payload => (sbyte)ByteAt(payload, 1),
            value => [unchecked((byte)(sbyte)value)]),
        new(
            DeviceFeature.SleepTimeout,
            new(MouseTarget, DevicePage, 0x87, 0x03),
            new(MouseTarget, DevicePage, 0x07, 0x03),
            SleepChoices,
            DecodeSleep,
            EncodeSleep),
        Toggle(DeviceFeature.ButtonCombinations, ButtonsPage, 0x01),
        new(
            DeviceFeature.ReceiverScreen,
            new(ReceiverTarget, ScreenPage, 0x86, 0x01),
            new(ReceiverTarget, ScreenPage, 0x06, 0x01),
            OffOn,
            payload => ByteAt(payload, 0) == 0 ? 0 : 1,
            value => [(byte)value]),
        new(
            DeviceFeature.ReceiverDefaultScreen,
            new(ReceiverTarget, ScreenPage, 0x8A, 0x01),
            new(ReceiverTarget, ScreenPage, 0x0A, 0x01),
            [1, 2, 3],
            payload => ByteAt(payload, 0),
            value => [(byte)value]),

        // The read takes 00 01 and the write ends with 01 02, as the vendor app sends them (hid.ts:1062, 1104).
        new(
            DeviceFeature.ReceiverDoubleTap,
            new(ReceiverTarget, ScreenPage, 0x8C, 0x03),
            new(ReceiverTarget, ScreenPage, 0x0C, 0x03),
            OffOn,
            payload => ByteAt(payload, 0) == 1 ? 1 : 0,
            value => [(byte)value, 0x01, 0x02])
        {
            ReadArgs = [0x00, 0x01],
        },
    ];

    /// <summary>The write commands of each feature Mousy writes. The allowlist opens them per validated feature.</summary>
    public static IReadOnlyDictionary<DeviceFeature, IReadOnlyList<Command>> Writes { get; } = new Dictionary<DeviceFeature, IReadOnlyList<Command>>(
    [
        new(DeviceFeature.DpiStages, [WriteDpiStages, WriteActiveDpiStage]),
        new(DeviceFeature.PollingRate, [WritePollingRate]),
        new(DeviceFeature.Profiles, [WriteActiveProfile, WriteProfileName]),
        new(DeviceFeature.ButtonRemap, [WriteButtonAction]),
        .. Settings.Select(setting => new KeyValuePair<DeviceFeature, IReadOnlyList<Command>>(setting.Feature, [setting.Write])),
    ]);

    // Writes send the first code of each rate; 0x10 (also 1000 Hz) is only ever read.
    private static readonly Dictionary<int, byte> PollingCodes = new()
    {
        [125] = 0x08,
        [250] = 0x04,
        [500] = 0x02,
        [1000] = 0x01,
        [2000] = 0x20,
        [4000] = 0x40,
        [8000] = 0x80,
    };

    private static readonly Dictionary<byte, int> PollingRates = new()
    {
        [0x08] = 125,
        [0x04] = 250,
        [0x02] = 500,
        [0x01] = 1000,
        [0x10] = 1000,
        [0x20] = 2000,
        [0x40] = 4000,
        [0x80] = 8000,
    };

    public static byte[] BuildRequest(Command command, ReadOnlySpan<byte> args)
    {
        if (args.Length > ReportLength - ArgsOffset)
        {
            throw new ArgumentOutOfRangeException(nameof(args), args.Length, "WLMOUSE request arguments exceed the 58-byte frame.");
        }

        byte[] report = new byte[ReportLength];
        report[0] = ReportId;
        report[TargetOffset] = command.Target;
        report[LengthOffset] = command.Length;
        report[PageOffset] = command.Page;
        report[CodeOffset] = command.Code;
        args.CopyTo(report.AsSpan(ArgsOffset));
        return report;
    }

    /// <summary>Returns null when the reply does not answer this command (stale or empty buffer).</summary>
    public static Reply? ParseReply(ReadOnlySpan<byte> report, Command command)
    {
        // Drop the report ID; some firmware also shifts the frame by one byte.
        ReadOnlySpan<byte> frame = report.IsEmpty ? report : report[1..];
        for (int offset = 0; offset <= 1; offset++)
        {
            if (frame.Length < offset + ReplyHeaderLength
                || frame[offset + 4] != command.Page
                || frame[offset + 5] != command.Code)
            {
                continue;
            }

            int available = frame.Length - offset - ReplyHeaderLength;
            int length = Math.Min(frame[offset + 3], available);
            byte[] payload = frame.Slice(offset + ReplyHeaderLength, length).ToArray();
            return new Reply(StatusOf(frame[offset]), payload);
        }

        return null;
    }

    public static BatteryStatus DecodeBattery(byte[] payload)
    {
        RequireLength(payload, 2, "battery");
        int percent = payload[1];
        return new BatteryStatus(percent > MaxBatteryPercent ? null : percent, payload[0] == 1);
    }

    public static int DecodeActiveProfile(byte[] payload)
    {
        RequireLength(payload, 1, "active profile");
        return Math.Max(1, (int)payload[0]);
    }

    public static string? DecodeFirmware(byte[] payload) =>
        payload.Length < 4 ? null : $"{payload[2]}.{payload[3]}";

    public static int DecodePollingRate(byte[] payload)
    {
        RequireLength(payload, 2, "polling rate");
        return PollingRates.TryGetValue(payload[1], out int hertz)
            ? hertz
            : throw new InvalidDataException($"WLMOUSE polling rate code 0x{payload[1]:X2} is unknown.");
    }

    public static IReadOnlyList<DpiStage> DecodeDpiStages(byte[] payload)
    {
        RequireLength(payload, 2, "DPI stages");
        int count = payload[1];
        if (count is < 1 or > MaxDpiStages)
        {
            throw new InvalidDataException($"WLMOUSE DPI stage count {count} is outside 1..{MaxDpiStages}.");
        }

        RequireLength(payload, 2 + (count * DpiStageBytes), "DPI stages");
        return [.. Enumerable.Range(0, count).Select(index => StageAt(payload, 2 + (index * DpiStageBytes)))];
    }

    /// <summary>The wire value is 1-based; the result is a 0-based index into the stages.</summary>
    public static int DecodeActiveDpiStage(byte[] payload, int stageCount)
    {
        RequireLength(payload, 2, "active DPI stage");
        return Math.Clamp((int)payload[1], 1, stageCount) - 1;
    }

    public static byte EncodePollingRate(int hertz) =>
        PollingCodes.TryGetValue(hertz, out byte code)
            ? code
            : throw new ArgumentOutOfRangeException(nameof(hertz), hertz, "WLMOUSE polling rate must be 125, 250, 500, 1000, 2000, 4000 or 8000 Hz.");

    public static void RequireValidDpi(int dpi, MouseLimits limits)
    {
        if (dpi < limits.MinDpi || dpi > limits.MaxDpi || dpi % limits.DpiStep != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(dpi), dpi, $"CompX DPI must be a multiple of {limits.DpiStep} from {limits.MinDpi} to {limits.MaxDpi}.");
        }
    }

    /// <summary>Arguments of the DPI table write: profile, stage count, then X and Y of each stage as u16 big-endian.</summary>
    public static byte[] EncodeDpiStages(byte profile, IReadOnlyList<DpiStage> stages)
    {
        ArgumentNullException.ThrowIfNull(stages);
        if (stages.Count is < 1 or > MaxDpiStages)
        {
            throw new ArgumentOutOfRangeException(nameof(stages), stages.Count, $"WLMOUSE takes 1 to {MaxDpiStages} DPI stages.");
        }

        byte[] args = new byte[2 + (stages.Count * DpiStageBytes)];
        args[0] = profile;
        args[1] = (byte)stages.Count;
        for (int index = 0; index < stages.Count; index++)
        {
            Span<byte> stage = args.AsSpan(2 + (index * DpiStageBytes), DpiStageBytes);
            BinaryPrimitives.WriteUInt16BigEndian(stage, checked((ushort)stages[index].X));
            BinaryPrimitives.WriteUInt16BigEndian(stage[2..], checked((ushort)stages[index].Y));
        }

        return args;
    }

    /// <summary>Null when the reply is too short; the id is big-endian in payload[4..5].</summary>
    public static ushort? DecodePairedProduct(byte[] payload) =>
        payload.Length < 6 ? null : BinaryPrimitives.ReadUInt16BigEndian(payload.AsSpan(4, 2));

    /// <summary>Tenths of a millimetre; 0 when the mouse reports no lift-off distance. See wlmouse.md 4.6.</summary>
    public static int DecodeLiftOff(byte code) => code switch
    {
        0x01 => 10,
        0x02 => 20,
        >= 0x80 => code & 0x7F,
        >= 0x11 and <= 0x19 => 10 + (code & 0x0F),
        _ => 0,
    };

    public static byte EncodeLiftOff(int tenths) => tenths switch
    {
        7 => 0x87,
        10 => 0x01,
        20 => 0x02,
        _ => throw new ArgumentOutOfRangeException(nameof(tenths), tenths, "WLMOUSE lift-off presets are 0.7, 1.0 and 2.0 mm."),
    };

    /// <summary>Seconds, 0 for never: the wire uses 0xFFFF, and 0 or 0xFF00 and above read as disabled.</summary>
    public static int DecodeSleep(byte[] payload)
    {
        RequireLength(payload, 3, "sleep timeout");
        int seconds = (payload[1] << 8) | payload[2];
        return seconds is 0 or >= SleepDisabledFrom ? 0 : seconds;
    }

    public static byte[] EncodeSleep(int seconds)
    {
        int wire = seconds == 0 ? SleepNeverOnWire : seconds;
        return [(byte)(wire >> 8), (byte)wire];
    }

    /// <summary>Null when the reply holds no count from 1 to 8: the profiles are then left out.</summary>
    public static int? DecodeProfileCount(byte[] payload) =>
        payload.Length >= 1 && payload[0] is >= 1 and <= MaxProfiles ? payload[0] : null;

    /// <summary>
    /// payload[1] is the byte count, the name follows; trailing zeros are padding. The Beast Miao's factory names are
    /// UTF-16LE (seen on firmware 2.11), the vendor app writes UTF-8: a zero byte inside the name means UTF-16LE.
    /// </summary>
    public static Encoding ProfileNameEncodingOf(byte[] payload)
    {
        RequireLength(payload, 2, "profile name");
        ReadOnlySpan<byte> name = payload.AsSpan(2, NameLength(payload)).TrimEnd((byte)0);
        return name.Contains((byte)0) ? Encoding.Unicode : Encoding.UTF8;
    }

    public static string DecodeProfileName(byte[] payload)
    {
        Encoding encoding = ProfileNameEncodingOf(payload);
        int length = NameLength(payload);

        // A UTF-16 count can stop before the last character's zero high byte.
        int whole = encoding == Encoding.Unicode ? Math.Min(length + (length % 2), payload.Length - 2) : length;
        return encoding.GetString(payload, 2, whole).TrimEnd('\0');
    }

    /// <summary>The name in the given encoding, rejected when empty or longer than 56 bytes in UTF-8 or UTF-16.</summary>
    public static byte[] EncodeProfileName(string name, Encoding encoding)
    {
        RequireProfileName(name);
        ArgumentNullException.ThrowIfNull(encoding);
        return encoding.GetBytes(name);
    }

    public static void RequireProfileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int bytes = ProfileStatus.StoredByteCount(name);
        if (bytes is < 1 or > MaxProfileNameBytes)
        {
            throw new ArgumentOutOfRangeException(nameof(name), bytes, $"WLMOUSE profile names take 1 to {MaxProfileNameBytes} bytes in UTF-8 and UTF-16.");
        }
    }

    private static int NameLength(byte[] payload) => Math.Min(payload[1], payload.Length - 2);

    private static WlMouseSetting Toggle(DeviceFeature feature, byte page, byte writeCode) => new(
        feature,
        new(MouseTarget, page, (byte)(writeCode | 0x80), 0x02),
        new(MouseTarget, page, writeCode, 0x02),
        OffOn,
        payload => ByteAt(payload, 1) == 1 ? 1 : 0,
        value => [(byte)value]);

    private static byte ByteAt(byte[] payload, int index)
    {
        RequireLength(payload, index + 1, "setting");
        return payload[index];
    }

    private static DpiStage StageAt(byte[] payload, int offset) =>
        new((payload[offset] << 8) | payload[offset + 1], (payload[offset + 2] << 8) | payload[offset + 3]);

    private static ReplyStatus StatusOf(byte status) => status switch
    {
        StatusOk or StatusOkAlternate => ReplyStatus.Ok,
        StatusUnsupported => ReplyStatus.Unsupported,
        _ => ReplyStatus.Pending,
    };

    public static void RequireLength(byte[] payload, int length, string field)
    {
        if (payload.Length < length)
        {
            throw new InvalidDataException($"WLMOUSE {field} reply has {payload.Length} bytes, expected at least {length}.");
        }
    }
}
