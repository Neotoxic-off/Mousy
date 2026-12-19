using System.Buffers.Binary;
using System.Text;

namespace Mousy.Core.Protocols.Logitech;

// Ported from OpenMouse mouse-protocol (AGPL-3.0, https://github.com/OpenMouse-Project/mouse-protocol, commit 69cc6b9d):
// src/logitech/index.ts (error frames, report-rate bitmap, battery states) and src/drivers/logitech/hidpp.ts (DPI list,
// report-rate mask, firmware, onboard mode). Byte layouts and every other source: docs/protocols/logitech-hidpp.md.

internal enum HidppReplyKind
{
    Success,
    Hidpp10Error,
    Hidpp20Error,
}

/// <summary>Parameters: the 16 bytes after the function byte, zero-padded after a short report. ErrorCode is 0 on success.</summary>
internal sealed record HidppReply(HidppReplyKind Kind, byte ErrorCode, byte[] Parameters)
{
    private const byte Hidpp10Busy = 0x07;
    private const byte Hidpp20Busy = 0x08;

    public bool IsBusy =>
        (Kind == HidppReplyKind.Hidpp10Error && ErrorCode == Hidpp10Busy) || (Kind == HidppReplyKind.Hidpp20Error && ErrorCode == Hidpp20Busy);
}

/// <summary>One HID++ 2.0 request. Function is the wire value (high nibble); a short report holds 3 parameters.</summary>
internal readonly record struct HidppRequest(byte Device, byte FeatureIndex, byte Function, byte[] Parameters);

/// <summary>One read function of one feature: the only kind of request Mousy sends.</summary>
internal readonly record struct HidppRead(ushort Feature, byte Function);

internal readonly record struct DpiRange(int Min, int Max, int Step);

/// <summary>HID++ 2.0 feature IDs Mousy reads (spec section 4).</summary>
internal static class HidppFeature
{
    public const ushort Root = 0x0000;
    public const ushort DeviceInfo = 0x0003;
    public const ushort BatteryLevel = 0x1000;
    public const ushort BatteryVoltage = 0x1001;
    public const ushort UnifiedBattery = 0x1004;
    public const ushort AdjustableDpi = 0x2201;
    public const ushort ExtendedDpi = 0x2202;
    public const ushort ReportRate = 0x8060;
    public const ushort ExtendedReportRate = 0x8061;
    public const ushort OnboardProfiles = 0x8100;
}

internal static class LogitechProtocol
{
    public const byte ShortReportId = 0x10;
    public const byte LongReportId = 0x11;
    public const int ShortReportLength = 7;
    public const int LongReportLength = 20;
    public const byte WiredDeviceIndex = 0xFF;
    public const byte RootIndex = 0x00;

    // Spec 2.3: free among the software IDs other tools use, and non-zero (0 marks device notifications).
    public const byte SoftwareId = 0x0C;

    private const int HeaderLength = 4;
    private const int ParameterCount = LongReportLength - HeaderLength;
    private const int ErrorCodeOffset = 5;
    private const byte FunctionMask = 0xF0;
    private const byte SoftwareIdMask = 0x0F;
    private const byte Hidpp10Error = 0x8F;
    private const byte Hidpp20Error = 0xFF;
    private const byte LastReceiverSlot = 0x06;
    private const byte InternalOrHiddenFeature = 0x60;
    private const byte FirmwareEntityType = 0x00;
    private const byte EntityTypeMask = 0x0F;
    private const int MaxPercent = 100;
    private const byte VoltageChargingFlag = 0x80;
    private const int DpiRangeMarker = 0xE000;
    private const int DpiStepMask = 0x1FFF;
    private const int MillisecondsPerSecond = 1000;
    private const int ReportRateBitmapBits = 8;
    private const byte OnboardMode = 0x01;

    public static readonly HidppRead GetFeature = new(HidppFeature.Root, 0x00);
    public static readonly HidppRead GetDeviceInfo = new(HidppFeature.DeviceInfo, 0x00);
    public static readonly HidppRead GetFirmwareInfo = new(HidppFeature.DeviceInfo, 0x10);
    public static readonly HidppRead GetUnifiedBattery = new(HidppFeature.UnifiedBattery, 0x10);
    public static readonly HidppRead GetBatteryLevel = new(HidppFeature.BatteryLevel, 0x00);
    public static readonly HidppRead GetBatteryVoltage = new(HidppFeature.BatteryVoltage, 0x00);
    public static readonly HidppRead GetSensorDpiList = new(HidppFeature.AdjustableDpi, 0x10);
    public static readonly HidppRead GetSensorDpi = new(HidppFeature.AdjustableDpi, 0x20);
    public static readonly HidppRead GetExtendedDpiRanges = new(HidppFeature.ExtendedDpi, 0x20);
    public static readonly HidppRead GetExtendedDpi = new(HidppFeature.ExtendedDpi, 0x50);
    public static readonly HidppRead GetReportRateList = new(HidppFeature.ReportRate, 0x00);
    public static readonly HidppRead GetReportRate = new(HidppFeature.ReportRate, 0x10);
    public static readonly HidppRead GetExtendedReportRateList = new(HidppFeature.ExtendedReportRate, 0x10);
    public static readonly HidppRead GetExtendedReportRate = new(HidppFeature.ExtendedReportRate, 0x20);
    public static readonly HidppRead GetOnboardInfo = new(HidppFeature.OnboardProfiles, 0x00);
    public static readonly HidppRead GetOnboardMode = new(HidppFeature.OnboardProfiles, 0x20);
    public static readonly HidppRead GetCurrentProfile = new(HidppFeature.OnboardProfiles, 0x40);

    /// <summary>Every request Mousy sends; the command policy allows these and nothing else.</summary>
    public static readonly IReadOnlySet<HidppRead> Reads = new HashSet<HidppRead>(
    [
        GetFeature, GetDeviceInfo, GetFirmwareInfo, GetUnifiedBattery, GetBatteryLevel, GetBatteryVoltage, GetSensorDpiList, GetSensorDpi,
        GetExtendedDpiRanges, GetExtendedDpi, GetReportRateList, GetReportRate, GetExtendedReportRateList, GetExtendedReportRate,
        GetOnboardInfo, GetOnboardMode, GetCurrentProfile,
    ]);

    // Spec 4.5: millivolts to percent, linear between points (same values in OpenMouse and Solaar).
    private static readonly (int Millivolts, int Percent)[] VoltageCurve =
    [
        (4186, 100), (4067, 90), (3989, 80), (3922, 70), (3859, 60), (3811, 50), (3778, 40),
        (3751, 30), (3717, 20), (3671, 10), (3646, 5), (3579, 2), (3500, 0),
    ];

    // Spec 4.7: 0x8061 rate codes 0 to 6.
    private static readonly int[] ExtendedReportRatesHz = [125, 250, 500, 1000, 2000, 4000, 8000];

    public static byte[] BuildRequest(HidppRequest request, bool longReport)
    {
        int length = longReport ? LongReportLength : ShortReportLength;
        if (request.Parameters.Length > length - HeaderLength)
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.Parameters.Length, $"A HID++ report of {length} bytes holds at most {length - HeaderLength} parameters.");
        }

        byte[] report = new byte[length];
        report[0] = longReport ? LongReportId : ShortReportId;
        report[1] = request.Device;
        report[2] = request.FeatureIndex;
        report[3] = (byte)((request.Function & FunctionMask) | SoftwareId);
        request.Parameters.CopyTo(report.AsSpan(HeaderLength));
        return report;
    }

    /// <summary>A short or long report of its exact length, with Mousy's software ID, to the cable (0xFF) or a receiver slot (1-6).</summary>
    public static bool IsMousyRequest(ReadOnlySpan<byte> report) =>
        ((report.Length == ShortReportLength && report[0] == ShortReportId) || (report.Length == LongReportLength && report[0] == LongReportId))
        && (report[1] == WiredDeviceIndex || report[1] is >= 1 and <= LastReceiverSlot)
        && (report[3] & SoftwareIdMask) == SoftwareId;

    /// <summary>
    /// The reply or the error frame of this request: same device index, and feature index and function echoed. Device
    /// notifications (software ID 0), other tools' replies and receiver (DJ) reports are not.
    /// </summary>
    public static bool IsReply(ReadOnlySpan<byte> request, ReadOnlySpan<byte> report)
    {
        if (report.Length <= ErrorCodeOffset || report[0] is not (ShortReportId or LongReportId) || report[1] != request[1])
        {
            return false;
        }

        bool isError = report[2] is Hidpp10Error or Hidpp20Error && report[3] == request[2] && report[4] == request[3];
        return isError || (report[2] == request[2] && report[3] == request[3]);
    }

    /// <summary>Decodes a report IsReply accepted.</summary>
    public static HidppReply ParseReply(byte[] report)
    {
        HidppReplyKind kind = report[2] switch
        {
            Hidpp10Error => HidppReplyKind.Hidpp10Error,
            Hidpp20Error => HidppReplyKind.Hidpp20Error,
            _ => HidppReplyKind.Success,
        };
        byte[] parameters = new byte[ParameterCount];
        report.AsSpan(HeaderLength, Math.Min(ParameterCount, report.Length - HeaderLength)).CopyTo(parameters);
        return new HidppReply(kind, kind == HidppReplyKind.Success ? (byte)0 : report[ErrorCodeOffset], parameters);
    }

    /// <summary>Root getFeature: null when the feature is absent, or internal or hidden (not meant for host software).</summary>
    public static byte? DecodeFeatureIndex(ReadOnlySpan<byte> parameters) =>
        parameters[0] == 0 || (parameters[1] & InternalOrHiddenFeature) != 0 ? null : parameters[0];

    /// <summary>getFwInfo, as Solaar shows it ("MPM 32.00.B0012"); null for an entity that is not the firmware.</summary>
    public static string? DecodeFirmware(ReadOnlySpan<byte> parameters)
    {
        if ((parameters[0] & EntityTypeMask) != FirmwareEntityType)
        {
            return null;
        }

        string name = Encoding.ASCII.GetString(parameters[1..4]).TrimEnd('\0');
        return $"{name} {parameters[4]:X2}.{parameters[5]:X2}.B{BinaryPrimitives.ReadUInt16BigEndian(parameters[6..]):X4}";
    }

    // 0x1004 charging state: 1 charging, 2 charging slowly (not the 0x1000 numbering, spec 4.5).
    public static BatteryStatus DecodeUnifiedBattery(ReadOnlySpan<byte> parameters) =>
        new(PercentOrUnknown(parameters[0]), parameters[2] is 1 or 2);

    // 0x1000 status: 1 charging, 2 almost full, 4 charging slowly.
    public static BatteryStatus DecodeBatteryLevel(ReadOnlySpan<byte> parameters) =>
        new(PercentOrUnknown(parameters[0]), parameters[2] is 1 or 2 or 4);

    public static BatteryStatus DecodeBatteryVoltage(ReadOnlySpan<byte> parameters) =>
        new(PercentFromVoltage(BinaryPrimitives.ReadUInt16BigEndian(parameters)), (parameters[2] & VoltageChargingFlag) != 0);

    public static int PercentFromVoltage(int millivolts)
    {
        if (millivolts >= VoltageCurve[0].Millivolts)
        {
            return MaxPercent;
        }

        for (int point = 1; point < VoltageCurve.Length; point++)
        {
            (int lowMillivolts, int lowPercent) = VoltageCurve[point];
            if (millivolts >= lowMillivolts)
            {
                (int highMillivolts, int highPercent) = VoltageCurve[point - 1];
                double share = (double)(millivolts - lowMillivolts) / (highMillivolts - lowMillivolts);
                return lowPercent + (int)Math.Round(share * (highPercent - lowPercent), MidpointRounding.AwayFromZero);
            }
        }

        return 0;
    }

    // 0x2202 getDpi: X at p1..p2, Y at p5..p6; a zero Y is read as X.
    public static DpiStage DecodeExtendedDpi(ReadOnlySpan<byte> parameters)
    {
        int x = BinaryPrimitives.ReadUInt16BigEndian(parameters[1..]);
        int y = BinaryPrimitives.ReadUInt16BigEndian(parameters[5..]);
        return new DpiStage(x, y == 0 ? x : y);
    }

    // 0x2201 getSensorDpi: current at p1..p2, default at p3..p4; a current of 0 means the default.
    public static DpiStage DecodeSensorDpi(ReadOnlySpan<byte> parameters)
    {
        int current = BinaryPrimitives.ReadUInt16BigEndian(parameters[1..]);
        int dpi = current == 0 ? BinaryPrimitives.ReadUInt16BigEndian(parameters[3..]) : current;
        return new DpiStage(dpi, dpi);
    }

    // 0x2202 getDpiRanges echoes sensor, direction and page before the list.
    public static DpiRange? DecodeExtendedDpiRanges(ReadOnlySpan<byte> parameters) => DecodeDpiList(parameters[3..]);

    // 0x2201 getSensorDpiList echoes the sensor before the list.
    public static DpiRange? DecodeSensorDpiList(ReadOnlySpan<byte> parameters) => DecodeDpiList(parameters[1..]);

    /// <summary>Big-endian values until 0000; a value of 0xE000 or more is a step (its low 13 bits) up to the next value.</summary>
    public static DpiRange? DecodeDpiList(ReadOnlySpan<byte> list)
    {
        int min = 0;
        int max = 0;
        int step = 0;
        for (int offset = 0; offset + 1 < list.Length; offset += 2)
        {
            int value = BinaryPrimitives.ReadUInt16BigEndian(list[offset..]);
            if (value == 0)
            {
                break;
            }

            if (value >= DpiRangeMarker)
            {
                step = step == 0 ? value & DpiStepMask : Math.Min(step, value & DpiStepMask);
                continue;
            }

            min = min == 0 ? value : Math.Min(min, value);
            max = Math.Max(max, value);
        }

        // shortcut: a list of single values (no range) reports step 1; exact only once DPI writes need it.
        return max == 0 ? null : new DpiRange(min, max, Math.Max(step, 1));
    }

    /// <summary>0x8061 rate code to hertz; 0 for a code the spec does not list.</summary>
    public static int DecodeExtendedReportRate(ReadOnlySpan<byte> parameters) =>
        parameters[0] < ExtendedReportRatesHz.Length ? ExtendedReportRatesHz[parameters[0]] : 0;

    // 0x8061 list: big-endian mask, bit N = rate code N.
    public static IReadOnlyList<int> DecodeExtendedReportRates(ReadOnlySpan<byte> parameters)
    {
        int mask = BinaryPrimitives.ReadUInt16BigEndian(parameters);
        return [.. ExtendedReportRatesHz.Where((_, code) => (mask & (1 << code)) != 0)];
    }

    /// <summary>0x8060 interval in ms to hertz; 0 when the mouse reports no interval.</summary>
    public static int DecodeReportRate(ReadOnlySpan<byte> parameters) => parameters[0] == 0 ? 0 : MillisecondsPerSecond / parameters[0];

    // 0x8060 list: bit i = an interval of (i + 1) ms. 0x8B = 1, 2, 4, 8 ms.
    public static IReadOnlyList<int> DecodeReportRates(ReadOnlySpan<byte> parameters)
    {
        byte bitmap = parameters[0];
        return [.. Enumerable.Range(0, ReportRateBitmapBits).Where(bit => (bitmap & (1 << bit)) != 0).Select(bit => MillisecondsPerSecond / (bit + 1)).Order()];
    }

    public static bool IsOnboardMode(ReadOnlySpan<byte> parameters) => parameters[0] == OnboardMode;

    /// <summary>
    /// getInfo p3 = profile count, getCurrentProfile p0..p1 = the active profile, read as 1-based (spec 4.8: the base is not
    /// verified on hardware). Null when the value is not a profile of the count. Names are not read.
    /// </summary>
    public static ProfileStatus? DecodeProfiles(ReadOnlySpan<byte> info, ReadOnlySpan<byte> current)
    {
        int count = info[3];
        int active = BinaryPrimitives.ReadUInt16BigEndian(current);
        return active >= 1 && active <= count ? new ProfileStatus(active, count, [], MaxNameBytes: 0) : null;
    }

    private static int? PercentOrUnknown(byte percent) => percent > MaxPercent ? null : percent;
}
