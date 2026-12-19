using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

// Vectors from docs/protocols/wlmouse.md section 6; the active profile is 2 in every reply below.
public sealed class WlMouseWriteTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    private static readonly byte[] ProfileTwo = Hex("00" + "A1000201" + "0085" + "02");
    private static readonly byte[] Polling1000 = Hex("00" + "A1000202" + "0180" + "0201");
    private static readonly byte[] Polling8000 = Hex("00" + "A1000202" + "0180" + "0280");
    private static readonly byte[] PollingWritten = Hex("00" + "A1000202" + "0100");
    private static readonly byte[] Stages800And1600 = Hex("00" + "A100020A" + "0181" + "0202" + "03200320" + "06400640");
    private static readonly byte[] Stages800And3200 = Hex("00" + "A100020A" + "0181" + "0202" + "03200320" + "0C800C80");
    private static readonly byte[] StagesWritten = Hex("00" + "A100020A" + "0101");
    private static readonly byte[] ActiveStage1 = Hex("00" + "A1000202" + "0182" + "0201");
    private static readonly byte[] ActiveStage2 = Hex("00" + "A1000202" + "0182" + "0202");
    private static readonly byte[] ActiveStageWritten = Hex("00" + "A1000202" + "0102");

    [Fact]
    public void BuildRequest_DpiTable400And800And1600_MatchesSpecVector5()
    {
        byte[] args = WlMouseProtocol.EncodeDpiStages(0x01, [new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(1600, 1600)]);

        byte[] report = WlMouseProtocol.BuildRequest(WlMouseProtocol.WriteDpiStages with { Length = (byte)args.Length }, args);

        Convert.ToHexString(report[1..21]).Should().Be("0000020E0101" + "0103" + "01900190" + "03200320" + "06400640");
    }

    [Theory]
    [InlineData(1000, "0000020201000101")]
    [InlineData(8000, "0000020201000180")]
    public void BuildRequest_PollingWrite_MatchesSpecVectors3And4(int hertz, string expected)
    {
        byte[] report = WlMouseProtocol.BuildRequest(WlMouseProtocol.WritePollingRate, [0x01, WlMouseProtocol.EncodePollingRate(hertz)]);

        Convert.ToHexString(report[1..9]).Should().Be(expected);
    }

    [Fact]
    public void EncodeDpiStages_SevenStages_Throws()
    {
        Action act = () => WlMouseProtocol.EncodeDpiStages(0x01, Enumerable.Repeat(new DpiStage(800, 800), 7).ToList());

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public async Task SetPollingRateAsync_NewRate_WritesOnActiveProfileThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Polling1000, PollingWritten, Polling8000);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetPollingRateAsync(8000, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
        Convert.ToHexString(transport.Sent[2][1..9]).Should().Be("0000020201000280");
    }

    [Fact]
    public async Task SetPollingRateAsync_RateAlreadySet_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Polling8000);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetPollingRateAsync(8000, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetPollingRateAsync_DeviceKeepsOldRate_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Polling1000, PollingWritten, Polling1000);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetPollingRateAsync(8000, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE kept 1000 Hz after writing 8000 Hz.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(300)]
    [InlineData(16000)]
    public async Task SetPollingRateAsync_UnknownRate_ThrowsAndSendsNothing(int hertz)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetPollingRateAsync(hertz, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetPollingRateAsync_WritesDisabled_ThrowsBeforeTheWriteLeaves()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Polling1000);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature>(), isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetPollingRateAsync(8000, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetActiveDpiStageAsync_OtherStage_WritesOneBasedStageOnActiveProfileThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600, ActiveStage2, ActiveStageWritten, ActiveStage1);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetActiveDpiStageAsync(0, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(5);
        Convert.ToHexString(transport.Sent[3][1..9]).Should().Be("0000020201020201");
    }

    [Fact]
    public async Task SetActiveDpiStageAsync_StageAlreadyActive_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600, ActiveStage1);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetActiveDpiStageAsync(0, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task SetActiveDpiStageAsync_DeviceStaysOnOldStage_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600, ActiveStage2, ActiveStageWritten, ActiveStage2);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveDpiStageAsync(0, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE stayed on DPI stage 2 after selecting stage 1.");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(2)]
    public async Task SetActiveDpiStageAsync_StageOutsideTheTable_ThrowsBeforeWriting(int stageIndex)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveDpiStageAsync(stageIndex, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetDpiStagesAsync_NewTable_WritesEveryStageOnActiveProfileThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600, StagesWritten, Stages800And3200);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetDpiStagesAsync([800, 3200], TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
        Convert.ToHexString(transport.Sent[2][1..17]).Should().Be("0000020A0101" + "0202" + "03200320" + "0C800C80");
    }

    [Fact]
    public async Task SetDpiStagesAsync_TableAlreadySet_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetDpiStagesAsync([800, 1600], TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetDpiStagesAsync_DeviceKeepsOldTable_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600, StagesWritten, Stages800And1600);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetDpiStagesAsync([800, 3200], TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE did not keep the DPI stages that were written.");
    }

    [Fact]
    public async Task SetDpiStagesAsync_DifferentStageCount_ThrowsBeforeWriting()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Stages800And1600);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetDpiStagesAsync([800, 1600, 3200], TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(-50)]
    [InlineData(0)]
    [InlineData(49)]
    [InlineData(825)]
    [InlineData(30050)]
    public async Task SetDpiStagesAsync_OutOfRangeOrOffStep_ThrowsAndSendsNothing(int dpi)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetDpiStagesAsync([800, dpi], TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(50)]
    [InlineData(30000)]
    public async Task SetDpiStagesAsync_LimitValues_AreWritten(int dpi)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        string stage = Convert.ToHexString([(byte)(dpi >> 8), (byte)dpi, (byte)(dpi >> 8), (byte)dpi]);
        transport.Reply(ProfileTwo, Stages800And1600, StagesWritten, Hex("00" + "A100020A" + "0181" + "0202" + "03200320" + stage));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetDpiStagesAsync([800, dpi], TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
    }

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
