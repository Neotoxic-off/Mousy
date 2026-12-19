using System.Globalization;
using System.Text;
using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

// Vectors from docs/protocols/wlmouse.md sections 4.3 and 4.10 (vector 15: Back -> Forward; vector 17: switch to profile 2).
public sealed class WlMouseProfileAndButtonTests
{
    private static readonly Func<TimeSpan, CancellationToken, Task> NoDelay = (_, _) => Task.CompletedTask;
    private static readonly byte[] ProfileOne = Reply("0085", "01");
    private static readonly byte[] ProfileTwo = Reply("0085", "02");
    private static readonly byte[] ThreeProfiles = Reply("0086", "03");

    [Fact]
    public async Task SetActiveProfileAsync_OtherProfile_WritesSpecVector17ThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ThreeProfiles, ProfileOne, Ack("0000020100" + "05" + "02"), ProfileTwo);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetActiveProfileAsync(2, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
        Convert.ToHexString(transport.Sent[0][1..7]).Should().Be("000002010086");
        Convert.ToHexString(transport.Sent[2]).Should().StartWith("00" + "0000020100" + "05" + "02" + "00");
    }

    [Fact]
    public async Task SetActiveProfileAsync_AlreadyActive_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ThreeProfiles, ProfileTwo);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetActiveProfileAsync(2, TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(9)]
    public async Task SetActiveProfileAsync_OutsideOneToEight_ThrowsAndSendsNothing(int profile)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveProfileAsync(profile, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetActiveProfileAsync_AboveProfileCount_ThrowsBeforeTheWrite()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ThreeProfiles);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveProfileAsync(4, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>().WithParameterName("profile");
        transport.Sent.Should().HaveCount(1);
    }

    [Fact]
    public async Task SetActiveProfileAsync_ReadBackDiffers_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ThreeProfiles, ProfileOne, Ack("0000020100" + "05" + "02"), ProfileOne);
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveProfileAsync(2, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE kept the active profile at 1 after writing 2.");
    }

    [Fact]
    public async Task SetActiveProfileAsync_ProfilesNotValidated_IsRejectedBeforeTheWrite()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ThreeProfiles, ProfileOne);
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature> { DeviceFeature.DpiStages }, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetActiveProfileAsync(2, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetProfileNameAsync_NewName_WritesUtf8OnActiveProfileThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Reply("008E", "0203" + "4F6C64"), Reply("008E", "0203" + "4F6C64"), Ack("0000020700" + "0E" + "0205C38974C3A9"), Reply("008E", "0205" + "C38974C3A9"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetProfileNameAsync("Été", TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(5);
        Convert.ToHexString(transport.Sent[1][1..9]).Should().Be("0000023A008E" + "0200");
        Convert.ToHexString(transport.Sent[3]).Should().StartWith("00" + "0000020700" + "0E" + "0205C38974C3A9" + "00");
    }

    [Fact]
    public async Task SetProfileNameAsync_Utf16FactoryName_WritesUtf16()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        string factory = "0111" + "500072006F00660069006C0065002000310000";
        transport.Reply(ProfileTwo, Reply("008E", factory), Reply("008E", factory), Ack("0000020600" + "0E" + "0204" + "48006900"), Reply("008E", "0204" + "48006900"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetProfileNameAsync("Hi", TestContext.Current.CancellationToken);

        Convert.ToHexString(transport.Sent[3]).Should().StartWith("00" + "0000020600" + "0E" + "0204" + "48006900" + "00");
    }

    [Fact]
    public async Task SetProfileNameAsync_SameName_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Reply("008E", "0204" + "576F726B"), Reply("008E", "0204" + "576F726B"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetProfileNameAsync("Work", TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(3);
    }

    [Fact]
    public async Task SetProfileNameAsync_ReadBackDiffers_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileTwo, Reply("008E", "0203" + "4F6C64"), Reply("008E", "0203" + "4F6C64"), Ack("0000020600" + "0E" + "0204576F726B"), Reply("008E", "0203" + "4F6C64"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetProfileNameAsync("Work", TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>().WithMessage("WLMOUSE kept the name of profile 2 at Old after writing Work.");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(29)]
    public async Task SetProfileNameAsync_EmptyOrOver56Bytes_ThrowsAndSendsNothing(int length)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetProfileNameAsync(new string('a', length), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public void EncodeProfileName_56TwoByteBytes_IsAccepted()
    {
        WlMouseProtocol.EncodeProfileName(new string('é', 28), Encoding.UTF8).Should().HaveCount(56);
    }

    [Theory]
    [InlineData("0104576F726B00000000", "Work")]
    [InlineData("0108576F726B00000000", "Work")]
    [InlineData("0109576F726B", "Work")]
    [InlineData("0100", "")]
    [InlineData("0111" + "500072006F00660069006C0065002000310000", "Profile 1")]
    [InlineData("0112" + "500072006F00660069006C006500200031000000", "Profile 1")]
    public void DecodeProfileName_ByteCountThenUtf8OrUtf16_TrimsPaddingAndShortReplies(string payloadHex, string expected)
    {
        WlMouseProtocol.DecodeProfileName(Hex(payloadHex)).Should().Be(expected);
    }

    [Theory]
    [InlineData("03", 3)]
    [InlineData("01", 1)]
    [InlineData("08", 8)]
    [InlineData("00", null)]
    [InlineData("09", null)]
    [InlineData("", null)]
    public void DecodeProfileCount_OneToEight_ElseNull(string payloadHex, int? expected)
    {
        WlMouseProtocol.DecodeProfileCount(Hex(payloadHex)).Should().Be(expected);
    }

    [Fact]
    public async Task SetButtonActionAsync_BackToForward_WritesSpecVector15ThenReadsBack()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileOne, ButtonReply("01", "0400" + "0101" + "04"), Ack("0000020603" + "00" + "0104000101" + "05"), ButtonReply("01", "0400" + "0101" + "05"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetButtonActionAsync(MouseButton.Back, new ButtonAction(ButtonActionKind.MouseButton, (int)MouseButton.Forward), TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(4);
        Convert.ToHexString(transport.Sent[1][1..12]).Should().Be("0000020F0380" + "0104" + "00FF0A");
        Convert.ToHexString(transport.Sent[2]).Should().StartWith("00" + "000002060300010400010105" + "00");
    }

    [Theory]
    [InlineData(ButtonActionKind.Disabled, 0, 0, "00" + "00")]
    [InlineData(ButtonActionKind.MouseButton, (int)MouseButton.Middle, 0, "01" + "01" + "03")]
    [InlineData(ButtonActionKind.Keyboard, 0x06, 0x01, "04" + "02" + "0106")]
    [InlineData(ButtonActionKind.Consumer, 0xCD, 0, "05" + "02" + "00CD")]
    [InlineData(ButtonActionKind.Consumer, 0xE9, 0, "05" + "02" + "00E9")]
    [InlineData(ButtonActionKind.DpiUp, 0, 0, "07" + "01" + "01")]
    [InlineData(ButtonActionKind.DpiDown, 0, 0, "07" + "01" + "02")]
    [InlineData(ButtonActionKind.DpiCycle, 0, 0, "07" + "01" + "06")]
    [InlineData(ButtonActionKind.ProfileCycle, 0, 0, "08" + "01" + "03")]
    [InlineData(ButtonActionKind.PollingCycle, 0, 0, "0D" + "01" + "03")]
    public void ButtonAction_EachSupportedKind_EncodesToTheSpecBytesAndDecodesBack(ButtonActionKind kind, int code, int modifiers, string wireHex)
    {
        ButtonAction action = new(kind, code, modifiers);

        byte[] encoded = WlMouseButtonActions.Encode(action);
        ButtonAction decoded = WlMouseButtonActions.Decode(Hex("010300" + wireHex));

        Convert.ToHexString(encoded).Should().Be(wireHex);
        decoded.Should().Be(action);
    }

    [Theory]
    [InlineData("02" + "05" + "0101020064", 0x02)]
    [InlineData("0E" + "01" + "03", 0x0E)]
    [InlineData("07" + "05" + "0503200320", 0x07)]
    [InlineData("07" + "01" + "07", 0x07)]
    [InlineData("10" + "03" + "000101", 0x10)]
    [InlineData("11" + "02" + "0001", 0x11)]
    [InlineData("01" + "01" + "10", 0x01)]
    [InlineData("33" + "00", 0x33)]
    public void DecodeButtonAction_DoubleClickLiftOffDpiLockCycleDownMacroScrollOrUnknown_IsOtherWithItsType(string wireHex, int type)
    {
        WlMouseButtonActions.Decode(Hex("010300" + wireHex)).Should().Be(new ButtonAction(ButtonActionKind.Other, type));
    }

    [Fact]
    public void DecodeButtonAction_TruncatedReply_ThrowsInvalidData()
    {
        Action act = () => WlMouseButtonActions.Decode(Hex("01030001"));

        act.Should().ThrowExactly<InvalidDataException>();
    }

    [Theory]
    [InlineData(ButtonActionKind.Other, 0x10, 0)]
    [InlineData(ButtonActionKind.MouseButton, 5, 0)]
    [InlineData(ButtonActionKind.MouseButton, -1, 0)]
    [InlineData(ButtonActionKind.Keyboard, 0, 0)]
    [InlineData(ButtonActionKind.Keyboard, 256, 0)]
    [InlineData(ButtonActionKind.Keyboard, 0x06, 256)]
    [InlineData(ButtonActionKind.Consumer, 0x10000, 0)]
    [InlineData(ButtonActionKind.Consumer, 0, 0)]
    [InlineData(ButtonActionKind.DpiUp, 1, 0)]
    public async Task SetButtonActionAsync_ActionOutsideWhatWlMouseTakes_ThrowsAndSendsNothing(ButtonActionKind kind, int code, int modifiers)
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetButtonActionAsync(MouseButton.Back, new ButtonAction(kind, code, modifiers), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetButtonActionAsync_UnknownButton_ThrowsAndSendsNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetButtonActionAsync((MouseButton)5, new ButtonAction(ButtonActionKind.Disabled), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<ArgumentOutOfRangeException>();
        transport.Sent.Should().BeEmpty();
    }

    [Fact]
    public async Task SetButtonActionAsync_AlreadyAssigned_WritesNothing()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileOne, ButtonReply("01", "0400" + "0701" + "01"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        await driver.SetButtonActionAsync(MouseButton.Back, new ButtonAction(ButtonActionKind.DpiUp), TestContext.Current.CancellationToken);

        transport.Sent.Should().HaveCount(2);
    }

    [Fact]
    public async Task SetButtonActionAsync_ReadBackDiffers_ThrowsInvalidData()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileOne, ButtonReply("01", "0400" + "0101" + "04"), Ack("0000020503" + "00" + "0104000000"), ButtonReply("01", "0400" + "0101" + "04"));
        using WlMouseDriver driver = new WlMouseDriver(transport, WlMouseDriver.WritableFeatures, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetButtonActionAsync(MouseButton.Back, new ButtonAction(ButtonActionKind.Disabled), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<InvalidDataException>();
    }

    [Fact]
    public async Task SetButtonActionAsync_ButtonRemapNotValidated_IsRejectedBeforeTheWrite()
    {
        using FakeHidTransport transport = new FakeHidTransport();
        transport.Reply(ProfileOne, ButtonReply("01", "0400" + "0101" + "04"));
        using WlMouseDriver driver = new WlMouseDriver(transport, new HashSet<DeviceFeature> { DeviceFeature.DpiStages }, isWireless: true, NoDelay);

        Func<Task> act = () => driver.SetButtonActionAsync(MouseButton.Back, new ButtonAction(ButtonActionKind.Disabled), TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>();
        transport.Sent.Should().HaveCount(2);
    }

    // A reply frame: status OK, target mouse, payload length, then page and command, then the payload.
    private static byte[] Reply(string pageAndCode, string payloadHex) =>
        Hex("00" + "A10002" + (payloadHex.Length / 2).ToString("X2", CultureInfo.InvariantCulture) + pageAndCode + payloadHex);

    private static byte[] ButtonReply(string profileHex, string payloadAfterProfileHex) => Reply("0380", profileHex + payloadAfterProfileHex);

    // The reply to a write echoes its header with the OK status.
    private static byte[] Ack(string writeHex) => Hex("00A1" + writeHex[2..]);

    private static byte[] Hex(string hex) => Convert.FromHexString(hex);
}
