using Mousy.Core;
using Mousy.Core.Protocols.Glorious;

namespace Mousy.Core.Tests;

// Settings block from OpenMouse src/drivers/glorious/sinowealth-hid.test.ts lines 23-45 (PMW3360, 1000 Hz, six stages
// 400 to 10000 with stage 3 active, slots 6 and 7 disabled); debounce frames from lines 149-156; firmware "1009" from
// libratbag data/devices/glorious-model-o-eternal.device.
public sealed class GloriousSinowealthTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;

    public static TheoryData<string, Func<IMouseDriver, Func<Task>>> SetMethods => new()
    {
        { "SetSetting", driver => () => driver.SetSettingAsync(DeviceFeature.Debounce, 8, CancellationToken.None) },
        { "SetDpiStages", driver => () => driver.SetDpiStagesAsync([800], CancellationToken.None) },
        { "SetPollingRate", driver => () => driver.SetPollingRateAsync(1000, CancellationToken.None) },
        { "SetActiveDpiStage", driver => () => driver.SetActiveDpiStageAsync(0, CancellationToken.None) },
        { "SetActiveProfile", driver => () => driver.SetActiveProfileAsync(1, CancellationToken.None) },
        { "SetProfileName", driver => () => driver.SetProfileNameAsync("Game", CancellationToken.None) },
        { "SetButtonAction", driver => () => driver.SetButtonActionAsync(MouseButton.Left, new ButtonAction(ButtonActionKind.Disabled, 0), CancellationToken.None) },
    };

    [Fact]
    public void BuildCommand_GetConfig_IsReport5ThenCommandZeroPadded()
    {
        Convert.ToHexString(GloriousSinowealthProtocol.BuildCommand(GloriousSinowealthProtocol.GetConfig)).Should().Be("051100000000");
    }

    [Fact]
    public void DecodeConfig_OpenMouseBlock_DecodesStagesActiveStagePollingAndLimits()
    {
        byte[] config = Block();

        GloriousSinowealthProtocol.IsValidConfig(config).Should().BeTrue();
        GloriousSinowealthProtocol.DecodeStages(config).Select(stage => stage.X).Should().Equal(400, 800, 1600, 3200, 5000, 10000);
        GloriousSinowealthProtocol.DecodeActiveStage(config, 6).Should().Be(2);
        GloriousSinowealthProtocol.DecodePollingRate(config).Should().Be(1000);
        GloriousSinowealthProtocol.LimitsOf(config).Should().Be(new MouseLimits(400, 12000, 100, [125, 250, 500, 1000]));
    }

    [Fact]
    public void DecodeStages_Pmw3389_HasNoOffsetByOne()
    {
        byte[] config = Block();
        config[9] = 0x0F;

        GloriousSinowealthProtocol.DecodeStages(config)[0].Should().Be(new DpiStage(300, 300));
    }

    [Fact]
    public void DecodeStages_IndependentAxes_ReadsXThenYOfEachSlot()
    {
        byte[] config = Block();
        config[10] = 0x84;
        Array.Clear(config, 13, 16);
        new byte[] { 7, 3, 15, 15 }.CopyTo(config, 13);

        GloriousSinowealthProtocol.DecodeStages(config).Take(2).Should().Equal(new DpiStage(800, 400), new DpiStage(1600, 1600));
    }

    [Fact]
    public void DecodeStages_UnknownSensor_Throws()
    {
        byte[] config = Block();
        config[9] = 0x77;

        Action act = () => GloriousSinowealthProtocol.DecodeStages(config);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(0x00)]
    [InlineData(0x70)]
    public void DecodeActiveStage_OutsideTheEnabledStages_Throws(byte stagesByte)
    {
        byte[] config = Block();
        config[11] = stagesByte;

        Action act = () => GloriousSinowealthProtocol.DecodeActiveStage(config, 6);

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(0, 0x08)]
    [InlineData(1, 0x12)]
    [InlineData(10, 0x00)]
    [InlineData(10, 0x05)]
    public void IsValidConfig_WrongReportCommandOrPollingCode_IsFalse(int offset, byte value)
    {
        byte[] config = Block();
        config[offset] = value;

        GloriousSinowealthProtocol.IsValidConfig(config).Should().BeFalse();
    }

    [Fact]
    public void IsValidConfig_TruncatedBlock_IsFalse()
    {
        GloriousSinowealthProtocol.IsValidConfig(Block()[..100]).Should().BeFalse();
    }

    [Theory]
    [InlineData("051A06000000", 12)]
    [InlineData("051A02000000", 4)]
    [InlineData("051A08000000", 16)]
    [InlineData("051106000000", null)]
    [InlineData("051AFF000000", null)]
    [InlineData("051A01000000", null)]
    public void DecodeDebounce_Reply_IsTwiceTheStoredValueOrNull(string hex, int? expected)
    {
        GloriousSinowealthProtocol.DecodeDebounce(Convert.FromHexString(hex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("050131303039", "1009")]
    [InlineData("050156313032", "V102")]
    [InlineData("050100000000", null)]
    [InlineData("051131303039", null)]
    public void DecodeFirmware_Reply_IsItsFourAsciiCharactersOrNull(string hex, string? expected)
    {
        GloriousSinowealthProtocol.DecodeFirmware(Convert.FromHexString(hex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("050100000000", CommandKind.Read)]
    [InlineData("051100000000", CommandKind.Read)]
    [InlineData("051A00000000", CommandKind.Read)]
    [InlineData("051A04000000", CommandKind.Forbidden)]
    [InlineData("050201000000", CommandKind.Forbidden)]
    [InlineData("052100000000", CommandKind.Forbidden)]
    [InlineData("053000000000", CommandKind.Forbidden)]
    [InlineData("057500000000", CommandKind.Forbidden)]
    [InlineData("041100000000", CommandKind.Forbidden)]
    [InlineData("0511000000", CommandKind.Forbidden)]
    public void CommandPolicy_Report_OnlyListedReadsWithZeroArgumentsPass(string hex, CommandKind expected)
    {
        new GloriousSinowealthCommandPolicy().Classify(Convert.FromHexString(hex)).Should().Be(expected);
    }

    [Fact]
    public void CommandPolicy_SettingsWrite_IsForbidden()
    {
        byte[] write = Block();
        write[3] = 167 - 8;

        new GloriousSinowealthCommandPolicy().Classify(write).Should().Be(CommandKind.Forbidden);
    }

    [Fact]
    public async Task ReadStatusAsync_BlockFirmwareAndDebounce_DecodesEveryField()
    {
        using FakeHidTransport commands = new();
        using FakeHidTransport config = new();
        config.Reply(Block());
        commands.Reply(Convert.FromHexString("050131303039"), Convert.FromHexString("051A04000000"));
        using GloriousSinowealthDriver driver = new(commands, config, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().Be(new MouseStatus(
            "1009",
            new BatteryStatus(null, false),
            [new DpiStage(400, 400), new DpiStage(800, 800), new DpiStage(1600, 1600), new DpiStage(3200, 3200), new DpiStage(5000, 5000), new DpiStage(10000, 10000)],
            ActiveDpiStage: 2,
            PollingRateHz: 1000,
            new MouseLimits(400, 12000, 100, [125, 250, 500, 1000]),
            [new(DeviceFeature.Debounce, 8, [4, 6, 8, 10, 12, 14, 16])]));
        commands.Sent.Select(Convert.ToHexString).Should().Equal("051100000000", "050100000000", "051A00000000");
        config.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadStatusAsync_NoShortAnswers_LeavesFirmwareAndDebounceOut()
    {
        using FakeHidTransport commands = new();
        using FakeHidTransport config = new();
        config.Reply(Block());
        using GloriousSinowealthDriver driver = new(commands, config, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status!.Firmware.Should().BeNull();
        status.Settings.Should().BeEmpty();
    }

    [Fact]
    public async Task ReadStatusAsync_SilentMouse_IsNullAfterThreeAttempts()
    {
        using FakeHidTransport commands = new();
        using FakeHidTransport config = new();
        using GloriousSinowealthDriver driver = new(commands, config, NoDelay);

        MouseStatus? status = await driver.ReadStatusAsync(TestContext.Current.CancellationToken);

        status.Should().BeNull();
        commands.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task ReadReceiverAsync_WiredMouse_IsNullWithoutSending()
    {
        using FakeHidTransport commands = new();
        using FakeHidTransport config = new();
        using GloriousSinowealthDriver driver = new(commands, config, NoDelay);

        ReceiverStatus? receiver = await driver.ReadReceiverAsync(TestContext.Current.CancellationToken);

        receiver.Should().BeNull();
        commands.Sent.Should().BeEmpty();
    }

    [Theory]
    [MemberData(nameof(SetMethods))]
    public async Task SetMethod_AnyValue_IsRejectedWithoutSending(string method, Func<IMouseDriver, Func<Task>> call)
    {
        ArgumentNullException.ThrowIfNull(call);
        using FakeHidTransport commands = new();
        using FakeHidTransport config = new();
        using GloriousSinowealthDriver driver = new(commands, config, NoDelay);

        await call(driver).Should().ThrowExactlyAsync<CommandRejectedException>(method);
        commands.Sent.Should().BeEmpty();
        config.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0xFF00, 6, true, false)]
    [InlineData(0xFF00, 520, false, true)]
    [InlineData(0xFF00, 64, false, false)]
    [InlineData(0x0001, 6, false, false)]
    [InlineData(0x000C, 520, false, false)]
    public void Interfaces_UsagePageAndLength_PickTheCommandAndSettingsCollections(int usagePage, int featureLength, bool isCommand, bool isConfig)
    {
        HidInterfaceInfo collection = new("path", 0x3794, 0xA000, 1, (ushort)usagePage, 1, "Model O Eternal", featureLength);

        GloriousSinowealthDriver.IsCommandInterface(collection).Should().Be(isCommand);
        GloriousSinowealthDriver.IsConfigInterface(collection).Should().Be(isConfig);
    }

    [Fact]
    public void Catalog_ModelOEternal_IsReadOnlyWithMacrosBlocked()
    {
        KnownDevice? device = DeviceCatalog.Find(0x3794, 0xA000);

        device!.Kind.Should().Be(DeviceKind.Mouse);
        device.Features.Should().OnlyContain(feature => feature.State == FeatureState.NotValidated || feature.Feature == DeviceFeature.Macros);
        device.Features.Should().Contain(new FeatureSupport(DeviceFeature.Macros, FeatureState.Blocked));
    }

    private static byte[] Block()
    {
        byte[] block = new byte[167];
        block[0] = 0x04;
        block[1] = 0x11;
        block[9] = 0x06;
        block[10] = 0x04;
        block[11] = (3 << 4) | 6;
        block[12] = 0b11000000;
        new byte[] { 3, 7, 15, 31, 49, 99, 0x55, 0x55 }.CopyTo(block, 13);
        return block;
    }
}
