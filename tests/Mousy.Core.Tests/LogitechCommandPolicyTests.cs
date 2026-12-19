using Mousy.Core;
using Mousy.Core.Protocols.Logitech;

namespace Mousy.Core.Tests;

// Allowlist and blacklist of docs/protocols/logitech-hidpp.md section 5; the device put each feature at index 9.
public sealed class LogitechCommandPolicyTests
{
    private const byte LearnedIndex = 0x09;

    [Theory]
    [InlineData(0x0003, "10FF090C000000")] // getDeviceInfo
    [InlineData(0x0003, "10FF091C000000")] // getFwInfo
    [InlineData(0x1004, "10FF091C000000")] // unified battery status
    [InlineData(0x1000, "10FF090C000000")] // battery level
    [InlineData(0x1001, "10FF090C000000")] // battery voltage
    [InlineData(0x2201, "10FF091C000000")] // getSensorDpiList
    [InlineData(0x2201, "10FF092C000000")] // getSensorDpi
    [InlineData(0x2202, "10FF092C000000")] // getDpiRanges
    [InlineData(0x2202, "10FF095C000000")] // getDpi
    [InlineData(0x8060, "10FF090C000000")] // getReportRateList
    [InlineData(0x8060, "10FF091C000000")] // getReportRate
    [InlineData(0x8061, "10FF091C010000")] // getReportRateList, Lightspeed
    [InlineData(0x8061, "10FF092C010000")] // getReportRate, Lightspeed
    [InlineData(0x8100, "10FF090C000000")] // getInfo
    [InlineData(0x8100, "10FF092C000000")] // getMode
    [InlineData(0x8100, "10FF094C000000")] // getCurrentProfile
    [InlineData(0x2202, "11FF095C00000000000000000000000000000000")] // long report
    public void Classify_ReadOfALearnedFeature_IsRead(int feature, string report)
    {
        PolicyWith((ushort)feature).Classify(Convert.FromHexString(report)).Should().Be(CommandKind.Read);
    }

    [Theory]
    [InlineData("10FF000C220200")] // cable
    [InlineData("1001000C220200")] // receiver slot 1
    [InlineData("1006000C220200")] // receiver slot 6
    public void Classify_RootGetFeature_IsReadBeforeAnyFeatureIsKnown(string report)
    {
        new LogitechCommandPolicy().Classify(Convert.FromHexString(report)).Should().Be(CommandKind.Read);
    }

    [Theory]
    [InlineData(0x2202, "10FF096C000000")] // setDpi
    [InlineData(0x2201, "10FF093C000000")] // setSensorDpi
    [InlineData(0x8060, "10FF092C000000")] // setReportRate
    [InlineData(0x8061, "10FF093C000000")] // setReportRate
    [InlineData(0x1001, "10FF091C000000")] // voltage write function
    [InlineData(0x8100, "10FF091C020000")] // setMode (host mode, persistent)
    [InlineData(0x8100, "10FF093C000000")] // setCurrentProfile
    [InlineData(0x8100, "10FF096C000000")] // memory address write
    [InlineData(0x8100, "10FF097C000000")] // memory write
    [InlineData(0x8100, "10FF098C000000")] // memory write end
    [InlineData(0x8100, "10FF09CC000000")] // setCurrentDpiIndex
    [InlineData(0x00C0, "10FF090C000000")] // DFU control legacy
    [InlineData(0x00C1, "10FF090C000000")] // DFU unsigned
    [InlineData(0x00C2, "10FF091C000000")] // DFU signed
    [InlineData(0x00C3, "10FF090C000000")] // DFU control
    [InlineData(0x00D0, "10FF090C000000")] // DFU
    [InlineData(0x1802, "10FF090C000000")] // device reset
    [InlineData(0x1E00, "10FF090C000000")] // enable hidden features
    public void Classify_WriteOrDangerousFeature_IsForbidden(int feature, string report)
    {
        PolicyWith((ushort)feature).Classify(Convert.FromHexString(report)).Should().Be(CommandKind.Forbidden);
    }

    [Theory]
    [InlineData("10FF1A0C000000")] // an index the device never named
    [InlineData("1001095C000000")] // index 9 was learned on the cable, not on slot 1
    [InlineData("10FF0951000000")] // another tool's software ID
    [InlineData("10FF095C0000")] // short report of the wrong length
    [InlineData("11FF095C000000")] // long report ID in a short report
    [InlineData("12FF095C000000")] // very long report ID
    [InlineData("1007095C000000")] // device index 7 (Powerplay mat)
    [InlineData("10FF001C000000")] // root getProtocolVersion: not sent by Mousy
    [InlineData("10FF002C000000")] // undocumented root function
    [InlineData("10FF8002000000")] // HID++ 1.0 set short register
    [InlineData("10FF83B5200000")] // HID++ 1.0 long register read: not sent by Mousy
    public void Classify_UnknownOrMalformedRequest_IsForbidden(string report)
    {
        PolicyWith(0x2202).Classify(Convert.FromHexString(report)).Should().Be(CommandKind.Forbidden);
    }

    private static LogitechCommandPolicy PolicyWith(ushort feature)
    {
        LogitechCommandPolicy policy = new();
        policy.Learn(LogitechProtocol.WiredDeviceIndex, LearnedIndex, feature);
        return policy;
    }
}
