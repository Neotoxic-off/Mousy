using Mousy.Core;

namespace Mousy.Core.Tests;

public sealed class DeviceDetectorTests
{
    private const ushort Vendor = 0xFF00;

    [Fact]
    public void Detect_EmptyInput_ReturnsNoDevice()
    {
        IReadOnlyList<DetectedDevice> devices = DeviceDetector.Detect([]);

        devices.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0x36A7, 0xA866, "WLMOUSE Beast Miao", DeviceKind.Mouse, DeviceSupport.Supported)]
    [InlineData(0x3367, 0x5026, "Endgame Gear KB65HE", DeviceKind.Keyboard, DeviceSupport.ReadOnly)]
    public void Detect_KnownDevice_UsesCatalogNameKindAndValidation(int vendorId, int productId, string name, DeviceKind kind, DeviceSupport support)
    {
        HidInterfaceInfo[] interfaces =
        [
            Collection((ushort)vendorId, (ushort)productId, interfaceNumber: 0, usagePage: 0x01, usage: 0x02),
            Collection((ushort)vendorId, (ushort)productId, interfaceNumber: 2, usagePage: Vendor, usage: 0x01),
        ];

        DetectedDevice device = DeviceDetector.Detect(interfaces).Single();

        device.Should().BeEquivalentTo(new
        {
            Name = name,
            Kind = kind,
            Support = support,
            Id = $"{vendorId:X4}:{productId:X4}",
        });
        device.Interfaces.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(0x02, 0x06, DeviceKind.Mouse)]
    [InlineData(0x06, 0x02, DeviceKind.Keyboard)]
    public void Detect_UnknownDeviceWithBothUsages_TakesKindFromLowestInterface(ushort firstUsage, ushort secondUsage, DeviceKind expected)
    {
        HidInterfaceInfo[] interfaces =
        [
            Collection(0x1234, 0x0001, interfaceNumber: 1, usagePage: 0x01, usage: secondUsage),
            Collection(0x1234, 0x0001, interfaceNumber: 0, usagePage: 0x01, usage: firstUsage),
        ];

        DetectedDevice device = DeviceDetector.Detect(interfaces).Single();

        device.Kind.Should().Be(expected);
        device.Support.Should().Be(DeviceSupport.Unsupported);
    }

    [Fact]
    public void Detect_DeviceWithoutKeyboardOrMouseCollection_IsDropped()
    {
        HidInterfaceInfo[] interfaces = [Collection(0x2708, 0x0006, interfaceNumber: 0, usagePage: 0x0C, usage: 0x01)];

        IReadOnlyList<DetectedDevice> devices = DeviceDetector.Detect(interfaces);

        devices.Should().BeEmpty();
    }

    [Theory]
    [InlineData("  Some Mouse ", "Some Mouse")]
    [InlineData("", "1234:0001")]
    [InlineData("   ", "1234:0001")]
    public void Detect_UnknownDevice_NamesItFromProductStringOrIds(string productName, string expected)
    {
        HidInterfaceInfo[] interfaces = [Collection(0x1234, 0x0001, interfaceNumber: 0, usagePage: 0x01, usage: 0x02, productName)];

        DetectedDevice device = DeviceDetector.Detect(interfaces).Single();

        device.Name.Should().Be(expected);
    }

    [Fact]
    public void Detect_MiceAndKeyboards_ListsMiceFirst()
    {
        HidInterfaceInfo[] interfaces =
        [
            Collection(0x3367, 0x5026, interfaceNumber: 0, usagePage: 0x01, usage: 0x06),
            Collection(0x36A7, 0xA866, interfaceNumber: 0, usagePage: 0x01, usage: 0x02),
        ];

        IReadOnlyList<DetectedDevice> devices = DeviceDetector.Detect(interfaces);

        devices.Select(device => device.Kind).Should().Equal(DeviceKind.Mouse, DeviceKind.Keyboard);
    }

    [Theory]
    [InlineData(0x0000, "0.00")]
    [InlineData(0x0102, "1.02")]
    [InlineData(0x1234, "12.34")]
    public void UsbRevision_BcdDevice_FormatsAsMajorDotMinor(int bcd, string expected)
    {
        HidInterfaceInfo collection = Collection(0x3367, 0x5026, interfaceNumber: 0, usagePage: 0x01, usage: 0x06) with { VersionNumber = (ushort)bcd };

        DetectedDevice device = DeviceDetector.Detect([collection]).Single();

        device.UsbRevision.Should().Be(expected);
    }

    private static HidInterfaceInfo Collection(
        ushort vendorId,
        ushort productId,
        int interfaceNumber,
        ushort usagePage,
        ushort usage,
        string productName = "") =>
        new($@"\\?\hid#{vendorId:x4}&{productId:x4}&mi_{interfaceNumber:x2}#{usagePage:x4}{usage:x4}", vendorId, productId, interfaceNumber, usagePage, usage, productName);
}
