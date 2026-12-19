using System.Buffers.Binary;

namespace Mousy.Core.Protocols.Razer;

// Ported from OpenMouse mouse-protocol (AGPL-3.0-or-later, Copyright (C) 2026 OpenMouse-Project), src/razer/codec.ts
// and src/drivers/razer/hid.ts. Byte layouts, sources and test vectors: docs/protocols/razer.md sections 4, 6 and 9.

internal enum RazerReplyStatus
{
    Ok,
    Unsupported,
}

/// <summary>A read: command class, command id (bit 7 set) and the argument byte count the mouse answers with.</summary>
internal readonly record struct RazerCommand(byte Class, byte Id, byte DataSize);

/// <summary>Args are the reply bytes from frame offset 8, as many as the reply's data size; empty when unsupported.</summary>
internal sealed record RazerReply(RazerReplyStatus Status, byte[] Args);

/// <summary>DPI stages as the mouse reports them; ActiveIndex is 0-based.</summary>
internal sealed record RazerDpiStages(IReadOnlyList<DpiStage> Stages, int ActiveIndex);

internal static class RazerProtocol
{
    public const byte ReportId = 0x00;

    /// <summary>The 90-byte frame plus the report ID that Windows puts first.</summary>
    public const int ReportLength = 91;

    // Report offsets, report ID included (frame offset + 1).
    public const int StatusOffset = 1;
    public const int TransactionIdOffset = 2;
    public const int DataSizeOffset = 6;
    public const int ClassOffset = 7;
    public const int IdOffset = 8;
    public const int CrcOffset = 89;
    private const int ArgsOffset = 9;
    private const int MaxArgs = 80;

    // The CRC skips frame bytes 0 (status) and 1 (transaction id).
    private const int CrcFirst = 3;

    private const byte StatusOk = 0x02;
    private const byte StatusUnsupported = 0x05;

    private const int BatteryScale = 255;
    private const int FullPercent = 100;
    private const int MaxDpiStages = 5;
    private const int StagesOffset = 3;
    private const int StageLength = 7;
    private const byte FirstPrintable = 0x20;
    private const byte LastPrintable = 0x7E;

    public static readonly RazerCommand ReadFirmware = new(0x00, 0x81, 0x02);
    public static readonly RazerCommand ReadSerial = new(0x00, 0x82, 0x16);
    public static readonly RazerCommand ReadDeviceMode = new(0x00, 0x84, 0x02);
    public static readonly RazerCommand ReadPollingRate = new(0x00, 0x85, 0x01);
    public static readonly RazerCommand ReadExtendedPollingRate = new(0x00, 0xC0, 0x02);
    public static readonly RazerCommand ReadDpi = new(0x04, 0x85, 0x07);
    public static readonly RazerCommand ReadDpiStages = new(0x04, 0x86, 0x26);
    public static readonly RazerCommand ReadBattery = new(0x07, 0x80, 0x02);
    public static readonly RazerCommand ReadLowBatteryThreshold = new(0x07, 0x81, 0x02);
    public static readonly RazerCommand ReadIdleTime = new(0x07, 0x83, 0x02);
    public static readonly RazerCommand ReadCharging = new(0x07, 0x84, 0x02);

    /// <summary>The 11 reads of docs/protocols/razer.md section 6: the only commands Mousy ever sends to a Razer.</summary>
    public static IReadOnlySet<RazerCommand> Reads { get; } = new HashSet<RazerCommand>(
    [
        ReadFirmware,
        ReadSerial,
        ReadDeviceMode,
        ReadPollingRate,
        ReadExtendedPollingRate,
        ReadDpi,
        ReadDpiStages,
        ReadBattery,
        ReadLowBatteryThreshold,
        ReadIdleTime,
        ReadCharging,
    ]);

    // Legacy polling is a divisor of 1000 Hz, extended (HyperPolling) a divisor of 8000 Hz.
    private static readonly Dictionary<byte, int> LegacyPollingRates = new() { [0x01] = 1000, [0x02] = 500, [0x04] = 250, [0x08] = 125 };

    private static readonly Dictionary<byte, int> ExtendedPollingRates = new()
    {
        [0x01] = 8000,
        [0x02] = 4000,
        [0x04] = 2000,
        [0x08] = 1000,
        [0x10] = 500,
        [0x20] = 250,
        [0x40] = 125,
    };

    public static byte[] BuildRequest(RazerCommand command, byte transactionId, ReadOnlySpan<byte> args)
    {
        if (args.Length > MaxArgs)
        {
            throw new ArgumentOutOfRangeException(nameof(args), args.Length, $"A Razer report carries at most {MaxArgs} argument bytes.");
        }

        byte[] report = new byte[ReportLength];
        report[TransactionIdOffset] = transactionId;
        report[DataSizeOffset] = command.DataSize;
        report[ClassOffset] = command.Class;
        report[IdOffset] = command.Id;
        args.CopyTo(report.AsSpan(ArgsOffset));
        report[CrcOffset] = Crc(report);
        return report;
    }

    /// <summary>XOR of frame bytes 2 to 87.</summary>
    public static byte Crc(ReadOnlySpan<byte> report)
    {
        byte crc = 0;
        foreach (byte value in report[CrcFirst..CrcOffset])
        {
            crc ^= value;
        }

        return crc;
    }

    /// <summary>
    /// Null when the reply is no answer yet: corrupt, stale (another command), busy, failed or timed out. A busy
    /// reply's arguments may be stale, so it is never taken as data.
    /// </summary>
    public static RazerReply? ParseReply(byte[] report, RazerCommand command)
    {
        ArgumentNullException.ThrowIfNull(report);
        if (report.Length < ReportLength || report[0] != ReportId || report[CrcOffset] != Crc(report.AsSpan(0, ReportLength)))
        {
            return null;
        }

        if (report[ClassOffset] != command.Class || report[IdOffset] != command.Id)
        {
            return null;
        }

        return report[StatusOffset] switch
        {
            StatusOk => new RazerReply(RazerReplyStatus.Ok, report[ArgsOffset..(ArgsOffset + Math.Min((int)report[DataSizeOffset], MaxArgs))]),
            StatusUnsupported => new RazerReply(RazerReplyStatus.Unsupported, []),
            _ => null,
        };
    }

    public static string DecodeFirmware(byte[] args)
    {
        RequireLength(args, 2, "firmware");
        return $"{args[0]}.{args[1]}";
    }

    /// <summary>ASCII up to the first zero byte; other non-printable bytes are dropped.</summary>
    public static string DecodeSerial(byte[] args)
    {
        ArgumentNullException.ThrowIfNull(args);
        return string.Concat(args.TakeWhile(value => value != 0).Where(value => value is >= FirstPrintable and <= LastPrintable).Select(value => (char)value)).Trim();
    }

    /// <summary>The level is on a 0..255 scale in the second byte.</summary>
    public static int DecodeBatteryPercent(byte[] args)
    {
        RequireLength(args, 2, "battery");
        return (int)Math.Round(args[1] * (double)FullPercent / BatteryScale, MidpointRounding.AwayFromZero);
    }

    public static bool DecodeCharging(byte[] args)
    {
        RequireLength(args, 2, "charging");
        return args[1] == 1;
    }

    /// <summary>Byte 0 echoes the store; X and Y follow, big-endian.</summary>
    public static DpiStage DecodeDpi(byte[] args)
    {
        RequireLength(args, 5, "DPI");
        return new DpiStage(BinaryPrimitives.ReadUInt16BigEndian(args.AsSpan(1)), BinaryPrimitives.ReadUInt16BigEndian(args.AsSpan(3)));
    }

    /// <summary>Store, active stage (1-based), count, then one 7-byte record per stage: number, X and Y big-endian, two zeros.</summary>
    public static RazerDpiStages DecodeDpiStages(byte[] args)
    {
        RequireLength(args, StagesOffset, "DPI stages");
        int count = args[2];
        if (count is < 1 or > MaxDpiStages)
        {
            throw new InvalidDataException($"Razer DPI stage count {count} is outside 1..{MaxDpiStages}.");
        }

        RequireLength(args, StagesOffset + (count * StageLength), "DPI stages");
        DpiStage[] stages = [.. Enumerable.Range(0, count).Select(index => StageAt(args, StagesOffset + (index * StageLength)))];
        return new RazerDpiStages(stages, Math.Clamp((int)args[1], 1, count) - 1);
    }

    public static int DecodePollingRate(byte[] args)
    {
        RequireLength(args, 1, "polling rate");
        return LegacyPollingRates.TryGetValue(args[0], out int hertz)
            ? hertz
            : throw new InvalidDataException($"Razer polling rate code 0x{args[0]:X2} is unknown.");
    }

    /// <summary>Byte 0 echoes the request; the rate code is byte 1.</summary>
    public static int DecodeExtendedPollingRate(byte[] args)
    {
        RequireLength(args, 2, "extended polling rate");
        return ExtendedPollingRates.TryGetValue(args[1], out int hertz)
            ? hertz
            : throw new InvalidDataException($"Razer extended polling rate code 0x{args[1]:X2} is unknown.");
    }

    private static DpiStage StageAt(byte[] args, int offset) =>
        new(BinaryPrimitives.ReadUInt16BigEndian(args.AsSpan(offset + 1)), BinaryPrimitives.ReadUInt16BigEndian(args.AsSpan(offset + 3)));

    private static void RequireLength(byte[] args, int length, string what)
    {
        ArgumentNullException.ThrowIfNull(args);
        if (args.Length < length)
        {
            throw new InvalidDataException($"Razer {what} reply has {args.Length} argument bytes, expected at least {length}.");
        }
    }
}
