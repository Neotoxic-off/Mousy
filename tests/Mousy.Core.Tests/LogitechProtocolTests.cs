using Mousy.Core;
using Mousy.Core.Protocols.Logitech;

namespace Mousy.Core.Tests;

// Vectors from docs/protocols/logitech-hidpp.md section 6.
public sealed class LogitechProtocolTests
{
    [Theory]
    [InlineData(0x01, 0x00, 0x00, "0003", "1001000C000300")] // vector 2: getFeature(0x0003), Lightspeed slot 1
    [InlineData(0x01, 0x00, 0x00, "1004", "1001000C100400")] // vector 3
    [InlineData(0x01, 0x00, 0x00, "2202", "1001000C220200")] // vector 4
    [InlineData(0x01, 0x06, 0x10, "", "1001061C000000")] // vector 5: unified battery status
    [InlineData(0x01, 0x0B, 0x20, "01", "10010B2C010000")] // vector 6: extended report rate, Lightspeed
    [InlineData(0x01, 0x09, 0x50, "00", "1001095C000000")] // vector 7: extended DPI getDpi
    [InlineData(0x01, 0x02, 0x10, "01", "1001021C010000")] // vector 15: firmware entity 1
    public void BuildRequest_SpecVector_IsShortReportWithSoftwareIdC(int device, int featureIndex, int function, string parameters, string expected)
    {
        byte[] report = LogitechProtocol.BuildRequest(
            new HidppRequest((byte)device, (byte)featureIndex, (byte)function, Convert.FromHexString(parameters)), longReport: false);

        Convert.ToHexString(report).Should().Be(expected);
    }

    [Fact]
    public void BuildRequest_LongOnlyInterface_IsLongReportPaddedTo20Bytes()
    {
        byte[] report = LogitechProtocol.BuildRequest(new HidppRequest(0xFF, 0x00, 0x00, [0x22, 0x02]), longReport: true);

        Convert.ToHexString(report).Should().Be("11FF000C2202" + new string('0', 28));
    }

    [Fact]
    public void BuildRequest_FourParametersInAShortReport_Throws()
    {
        Action act = () => LogitechProtocol.BuildRequest(new HidppRequest(0xFF, 0x00, 0x00, [1, 2, 3, 4]), longReport: false);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("1001000C000300", "1001000C020004")] // vector 2: the reply
    [InlineData("1001095C000000", "1101095C000640")] // vector 7: a long reply to a short request
    [InlineData("10020005000300", "10028F00050800")] // vector 11: HID++ 1.0 error, empty receiver slot
    [InlineData("10FF0D15000000", "10FF8F0D150A00")] // vector 9: HID++ 1.0 error
    [InlineData("10010D15000000", "1101FF0D150900")] // vector 10: HID++ 2.0 error
    public void IsReply_ReplyOrErrorEchoingTheRequest_IsAccepted(string request, string report)
    {
        LogitechProtocol.IsReply(Convert.FromHexString(request), Convert.FromHexString(report)).Should().BeTrue();
    }

    [Theory]
    [InlineData("10010B00010300")] // rate-change notification: software ID 0
    [InlineData("10010B2D030000")] // G HUB's reply (software ID 0xD)
    [InlineData("10020B2C030000")] // another device index
    [InlineData("20010B2C030000")] // DJ report from the receiver
    [InlineData("10018F0B1D0900")] // error for another request
    [InlineData("10010B2C03")] // too short to hold an error code
    public void IsReply_UnrelatedReport_IsSkipped(string report)
    {
        LogitechProtocol.IsReply(Convert.FromHexString("10010B2C010000"), Convert.FromHexString(report)).Should().BeFalse();
    }

    [Theory]
    [InlineData("10028F00050800", "Hidpp10Error", 0x08, false)]
    [InlineData("10028F00050700", "Hidpp10Error", 0x07, true)]
    [InlineData("1101FF0D150900", "Hidpp20Error", 0x09, false)]
    [InlineData("1101FF0D150800", "Hidpp20Error", 0x08, true)]
    [InlineData("1001000C020004", "Success", 0x00, false)]
    public void ParseReply_Frame_GivesKindCodeAndBusy(string report, string kind, int errorCode, bool isBusy)
    {
        HidppReply reply = LogitechProtocol.ParseReply(Convert.FromHexString(report));

        (reply.Kind.ToString(), reply.ErrorCode, reply.IsBusy).Should().Be((kind, (byte)errorCode, isBusy));
    }

    [Fact]
    public void ParseReply_ShortReply_PadsParametersTo16Bytes()
    {
        HidppReply reply = LogitechProtocol.ParseReply(Convert.FromHexString("1001000C020004"));

        Convert.ToHexString(reply.Parameters).Should().Be("020004" + new string('0', 26));
    }

    [Theory]
    [InlineData("020004", 2)] // vector 2: index 2
    [InlineData("000000", null)] // absent
    [InlineData("1A4000", null)] // hidden
    [InlineData("1A2000", null)] // internal
    public void DecodeFeatureIndex_GetFeatureReply_IsIndexOrNull(string parameters, int? expected)
    {
        LogitechProtocol.DecodeFeatureIndex(Convert.FromHexString(parameters)).Should().Be((byte?)expected);
    }

    [Theory]
    [InlineData("004D504D32000012", "MPM 32.00.B0012")] // vector 15
    [InlineData("014D504D32000012", null)] // bootloader entity
    public void DecodeFirmware_FwInfo_IsSolaarStyleVersionForTheFirmwareEntity(string parameters, string? expected)
    {
        LogitechProtocol.DecodeFirmware(Convert.FromHexString(parameters)).Should().Be(expected);
    }

    [Theory]
    [InlineData("600800", 96, false)] // vector 5: 96 %, discharging
    [InlineData("320401", 50, true)] // charging
    [InlineData("320402", 50, true)] // charging slowly
    [InlineData("640803", 100, false)] // full
    [InlineData("FF0000", null, false)] // above 100: no reading
    public void DecodeUnifiedBattery_Status_IsPercentAndCharging(string parameters, int? percent, bool isCharging)
    {
        LogitechProtocol.DecodeUnifiedBattery(Convert.FromHexString(parameters)).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Theory]
    [InlineData("500000", 80, false)]
    [InlineData("500002", 80, true)] // almost full: still charging
    [InlineData("500004", 80, true)] // charging slowly
    [InlineData("640003", 100, false)] // full
    public void DecodeBatteryLevel_Status_IsPercentAndCharging(string parameters, int percent, bool isCharging)
    {
        LogitechProtocol.DecodeBatteryLevel(Convert.FromHexString(parameters)).Should().Be(new BatteryStatus(percent, isCharging));
    }

    [Fact]
    public void DecodeBatteryVoltage_3811MillivoltsCharging_Is50PercentCharging()
    {
        LogitechProtocol.DecodeBatteryVoltage(Convert.FromHexString("0EE380")).Should().Be(new BatteryStatus(50, IsCharging: true));
    }

    [Theory]
    [InlineData(4300, 100)]
    [InlineData(4186, 100)]
    [InlineData(3950, 74)] // between 3922 (70 %) and 3989 (80 %)
    [InlineData(3500, 0)]
    [InlineData(3000, 0)]
    public void PercentFromVoltage_Millivolts_IsLinearBetweenCurvePoints(int millivolts, int expected)
    {
        LogitechProtocol.PercentFromVoltage(millivolts).Should().Be(expected);
    }

    [Theory]
    [InlineData("00064000000640", 1600, 1600)] // vector 7
    [InlineData("00064000000000", 1600, 1600)] // no Y axis
    [InlineData("00032000000640", 800, 1600)]
    public void DecodeExtendedDpi_GetDpi_IsXAndY(string parameters, int x, int y)
    {
        LogitechProtocol.DecodeExtendedDpi(Convert.FromHexString(parameters + "0000")).Should().Be(new DpiStage(x, y));
    }

    [Theory]
    [InlineData("0003200640", 800)]
    [InlineData("0000000640", 1600)] // current 0: the default
    public void DecodeSensorDpi_GetSensorDpi_IsCurrentOrDefault(string parameters, int dpi)
    {
        LogitechProtocol.DecodeSensorDpi(Convert.FromHexString(parameters)).Should().Be(new DpiStage(dpi, dpi));
    }

    [Theory]
    [InlineData("0064E0327D000000", 100, 32000, 50)] // 100 to 32000 by 50
    [InlineData("019003200640000000", 400, 1600, 1)] // single values
    public void DecodeDpiList_List_IsRange(string list, int min, int max, int step)
    {
        LogitechProtocol.DecodeDpiList(Convert.FromHexString(list)).Should().Be(new DpiRange(min, max, step));
    }

    [Fact]
    public void DecodeDpiList_EmptyList_IsNull()
    {
        LogitechProtocol.DecodeDpiList(new byte[8]).Should().BeNull();
    }

    [Theory]
    [InlineData(0x03, 1000)] // vector 6
    [InlineData(0x06, 8000)]
    [InlineData(0x09, 0)] // unknown code
    public void DecodeExtendedReportRate_Code_IsHertz(int code, int hertz)
    {
        LogitechProtocol.DecodeExtendedReportRate([(byte)code]).Should().Be(hertz);
    }

    [Fact]
    public void DecodeExtendedReportRates_Mask007F_IsEveryRateUpTo8000()
    {
        LogitechProtocol.DecodeExtendedReportRates([0x00, 0x7F]).Should().Equal(125, 250, 500, 1000, 2000, 4000, 8000);
    }

    [Fact]
    public void DecodeReportRates_Bitmap8B_Is125To1000Hertz()
    {
        // Vector 8, copied from OpenMouse hidpp.test.ts.
        LogitechProtocol.DecodeReportRates([0x8B]).Should().Equal(125, 250, 500, 1000);
    }

    [Theory]
    [InlineData(1, 1000)]
    [InlineData(8, 125)]
    [InlineData(0, 0)]
    public void DecodeReportRate_IntervalInMilliseconds_IsHertz(int milliseconds, int hertz)
    {
        LogitechProtocol.DecodeReportRate([(byte)milliseconds]).Should().Be(hertz);
    }

    [Theory]
    [InlineData("0002", 2)]
    [InlineData("0005", 5)]
    public void DecodeProfiles_ActiveWithinCount_IsOneBasedProfile(string current, int active)
    {
        LogitechProtocol.DecodeProfiles(Convert.FromHexString("01030105"), Convert.FromHexString(current))
            .Should().Be(new ProfileStatus(active, 5, [], 0));
    }

    [Theory]
    [InlineData("0000")]
    [InlineData("0006")]
    public void DecodeProfiles_ActiveOutsideCount_IsNull(string current)
    {
        LogitechProtocol.DecodeProfiles(Convert.FromHexString("01030105"), Convert.FromHexString(current)).Should().BeNull();
    }
}
