using Mousy.Core;
using Mousy.Core.Protocols.Razer;

namespace Mousy.Core.Tests;

// Vectors from docs/protocols/razer.md section 9: a Windows 11 capture of a DeathAdder V3 Pro and OpenMouse's tests.
public sealed class RazerProtocolTests
{
    [Theory]
    [InlineData(0x00, 0x81, 0x02, "", "001F000000020081", 0x83)]
    [InlineData(0x00, 0x82, 0x16, "", "001F000000160082", 0x94)]
    [InlineData(0x07, 0x80, 0x02, "", "001F000000020780", 0x85)]
    [InlineData(0x07, 0x84, 0x02, "", "001F000000020784", 0x81)]
    [InlineData(0x07, 0x83, 0x02, "", "001F000000020783", 0x86)]
    [InlineData(0x07, 0x81, 0x02, "", "001F000000020781", 0x84)]
    [InlineData(0x04, 0x85, 0x07, "01", "001F00000007048501", 0x87)]
    [InlineData(0x00, 0x85, 0x01, "", "001F000000010085", 0x84)]
    public void BuildRequest_CapturedRead_IsReportIdThenTheCapturedFrameAndCrc(byte commandClass, byte id, byte dataSize, string args, string frame, byte crc)
    {
        byte[] report = RazerProtocol.BuildRequest(new RazerCommand(commandClass, id, dataSize), 0x1F, Convert.FromHexString(args));

        report.Should().HaveCount(91);
        Convert.ToHexString(report).Should().StartWith("00" + frame);
        report[89].Should().Be(crc);
    }

    [Fact]
    public void BuildRequest_TransactionId_IsOutsideTheCrc()
    {
        byte[] onId1F = RazerProtocol.BuildRequest(RazerProtocol.ReadDpi, 0x1F, [0x01]);
        byte[] onId3F = RazerProtocol.BuildRequest(RazerProtocol.ReadDpi, 0x3F, [0x01]);

        onId1F[89].Should().Be(onId3F[89]);
    }

    [Fact]
    public void BuildRequest_ArgumentsLongerThanTheFrame_Throws()
    {
        Action act = () => RazerProtocol.BuildRequest(RazerProtocol.ReadFirmware, 0x1F, new byte[81]);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData("021F0000000200810201", 0x80, "2.1")]
    [InlineData("021F000000020081010C", 0x8E, "1.12")]
    public void ParseReply_CapturedFirmware_DecodesTheVersion(string frame, byte crc, string expected)
    {
        byte[] args = OkArgs(RazerProtocol.ParseReply(Report(frame, crc), RazerProtocol.ReadFirmware));

        RazerProtocol.DecodeFirmware(args).Should().Be(expected);
    }

    [Theory]
    [InlineData("021F0000000207800040", 0xC5, 25)]
    [InlineData("021F0000000207800043", 0xC6, 26)]
    public void ParseReply_CapturedBattery_DecodesThePercent(string frame, byte crc, int expected)
    {
        byte[] args = OkArgs(RazerProtocol.ParseReply(Report(frame, crc), RazerProtocol.ReadBattery));

        RazerProtocol.DecodeBatteryPercent(args).Should().Be(expected);
    }

    [Theory]
    [InlineData("021F0000000207840000", 0x81, false)]
    [InlineData("021F0000000207840001", 0x80, true)]
    public void ParseReply_CapturedCharging_DecodesTheState(string frame, byte crc, bool expected)
    {
        byte[] args = OkArgs(RazerProtocol.ParseReply(Report(frame, crc), RazerProtocol.ReadCharging));

        RazerProtocol.DecodeCharging(args).Should().Be(expected);
    }

    [Fact]
    public void ParseReply_CapturedDpi_DecodesBothAxesBigEndian()
    {
        byte[] args = OkArgs(RazerProtocol.ParseReply(Report("021F0000000704850106400640", 0x87), RazerProtocol.ReadDpi));

        RazerProtocol.DecodeDpi(args).Should().Be(new DpiStage(1600, 1600));
    }

    [Fact]
    public void ParseReply_CapturedLegacyPolling_Decodes1000Hz()
    {
        byte[] args = OkArgs(RazerProtocol.ParseReply(Report("021F00000001008501", 0x85), RazerProtocol.ReadPollingRate));

        RazerProtocol.DecodePollingRate(args).Should().Be(1000);
    }

    [Theory]
    [InlineData(0x05, "Unsupported")]
    [InlineData(0x00, "None")]
    [InlineData(0x01, "None")]
    [InlineData(0x03, "None")]
    [InlineData(0x04, "None")]
    public void ParseReply_StatusByte_OnlyNotSupportedIsAnAnswerBesidesSuccess(byte status, string expected)
    {
        RazerReply? reply = RazerProtocol.ParseReply(Report($"{status:X2}1F00000001008500", 0x84), RazerProtocol.ReadPollingRate);

        (reply?.Status.ToString() ?? "None").Should().Be(expected);
    }

    [Theory]
    [InlineData("021F00000002078000FA", 0x7F)]
    [InlineData("021F0000000200810201", 0x00)]
    public void ParseReply_ReplyForAnotherCommandOrBadCrc_IsNoAnswer(string frame, byte crc)
    {
        RazerProtocol.ParseReply(Report(frame, crc), RazerProtocol.ReadFirmware).Should().BeNull();
    }

    [Fact]
    public void ParseReply_ShortReport_IsNoAnswer()
    {
        RazerProtocol.ParseReply(Report("021F0000000200810201", 0x80)[..65], RazerProtocol.ReadFirmware).Should().BeNull();
    }

    [Fact]
    public void ParseReply_OtherReportId_IsNoAnswer()
    {
        byte[] report = Report("021F0000000200810201", 0x80);
        report[0] = 0x01;

        RazerProtocol.ParseReply(report, RazerProtocol.ReadFirmware).Should().BeNull();
    }

    [Theory]
    [InlineData(0x00, 0)]
    [InlineData(0x40, 25)]
    [InlineData(0xFA, 98)]
    [InlineData(0xFD, 99)]
    [InlineData(0xFF, 100)]
    public void DecodeBatteryPercent_Level_IsRoundedOnThe255Scale(byte level, int expected)
    {
        RazerProtocol.DecodeBatteryPercent([0x00, level]).Should().Be(expected);
    }

    [Fact]
    public void DecodeDpiStages_OpenMouseVector_FiveStagesWithTheThirdActive()
    {
        byte[] args = Convert.FromHexString("000305" + "01019001900000" + "02032003200000" + "03064006400000" + "040C800C800000" + "05190019000000");

        RazerDpiStages stages = RazerProtocol.DecodeDpiStages(args);

        stages.Stages.Should().Equal(new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(1600, 1600), new DpiStage(3200, 3200), new DpiStage(6400, 6400));
        stages.ActiveIndex.Should().Be(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void DecodeDpiStages_CountOutside1To5_Throws(byte count)
    {
        byte[] args = new byte[80];
        args[2] = count;

        Action act = () => RazerProtocol.DecodeDpiStages(args);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData("01", 1000)]
    [InlineData("02", 500)]
    [InlineData("04", 250)]
    [InlineData("08", 125)]
    public void DecodePollingRate_Divisor_IsAFractionOf1000Hz(string args, int expected)
    {
        RazerProtocol.DecodePollingRate(Convert.FromHexString(args)).Should().Be(expected);
    }

    [Theory]
    [InlineData("0001", 8000)]
    [InlineData("0004", 2000)]
    [InlineData("0040", 125)]
    public void DecodeExtendedPollingRate_SecondByte_IsAFractionOf8000Hz(string args, int expected)
    {
        RazerProtocol.DecodeExtendedPollingRate(Convert.FromHexString(args)).Should().Be(expected);
    }

    [Fact]
    public void DecodePollingRate_UnknownCode_Throws()
    {
        Action act = () => RazerProtocol.DecodePollingRate([0x03]);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Fact]
    public void DecodeExtendedPollingRate_UnknownCode_Throws()
    {
        Action act = () => RazerProtocol.DecodeExtendedPollingRate([0x00, 0x03]);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData("504D3231343048313233343536373800FF41", "PM2140H12345678")]
    [InlineData("20410742432000", "ABC")]
    public void DecodeSerial_Ascii_StopsAtZeroAndDropsNonPrintableBytes(string args, string expected)
    {
        RazerProtocol.DecodeSerial(Convert.FromHexString(args)).Should().Be(expected);
    }

    // A 91-byte report: report ID 0, the frame, zero padding, and the given CRC at frame byte 88.
    private static byte[] Report(string frame, byte crc)
    {
        byte[] report = new byte[91];
        Convert.FromHexString(frame).CopyTo(report, 1);
        report[89] = crc;
        return report;
    }

    private static byte[] OkArgs(RazerReply? reply) =>
        reply is { Status: RazerReplyStatus.Ok } ? reply.Args : throw new InvalidOperationException("Expected a success reply.");
}
