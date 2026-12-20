using Mousy.Core;
using Mousy.Core.Protocols.WlMouse;

namespace Mousy.Core.Tests;

public sealed class DeviceCatalogTests
{
    private const ushort WlMouseVendorId = 0x36A7;

    [Fact]
    public void Catalog_EditableFeatures_AreOnlyThoseADriverWrites()
    {
        IEnumerable<(ushort VendorId, DeviceFeature Feature)> editable = DeviceCatalog.All
            .SelectMany(device => device.Features
                .Where(feature => feature.State == FeatureState.Editable)
                .Select(feature => (device.VendorId, feature.Feature)));

        editable.Should().BeSubsetOf(WlMouseDriver.WritableFeatures.Select(feature => (WlMouseVendorId, feature)));
    }

    [Fact]
    public void Catalog_EveryDevice_ListsEachFeatureOnce()
    {
        DeviceCatalog.All.Should().AllSatisfy(device =>
            device.Features.Select(feature => feature.Feature).Should().OnlyHaveUniqueItems());
    }

    [Fact]
    public void Catalog_EveryModelName_StartsWithItsBrand()
    {
        DeviceCatalog.All.Should().OnlyContain(device => device.Name.StartsWith(DeviceCatalog.BrandOf(device) + " ", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0x373E, 0x001C, "Lamzu")]
    [InlineData(0x373E, 0x006B, "CRDRAKO")]
    [InlineData(0x373E, 0x0047, "Attack Shark")]
    [InlineData(0x36A7, 0xA882, "WLMOUSE")]
    public void BrandOf_DeviceOnTheSharedCompxOdmId_IsItsRowBrand(int vendorId, int productId, string brand)
    {
        KnownDevice device = DeviceCatalog.Find((ushort)vendorId, (ushort)productId) ?? throw new InvalidOperationException("Device missing.");

        DeviceCatalog.BrandOf(device).Should().Be(brand);
    }

    [Fact]
    public void BrandOf_VendorOutsideTheCatalog_Throws()
    {
        Action act = () => DeviceCatalog.BrandOf(0xFFFF);

        act.Should().ThrowExactly<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void Catalog_EveryUsbId_IsListedOnce()
    {
        DeviceCatalog.All.Select(device => device.Id).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void Catalog_OnlyHardwareValidatedIds_AreSupported()
    {
        // Writes are enabled only for Supported devices: a same-protocol model must stay read-only until tested.
        DeviceCatalog.All.Where(device => device.Support == DeviceSupport.Supported).Select(device => device.Id)
            .Should().Equal("36A7:A866", "36A7:A867");
    }

    [Fact]
    public void Catalog_WlMouseReceiverScreenSettings_AreListedOnReceiversOnly()
    {
        DeviceCatalog.All.Where(device => device.VendorId == WlMouseVendorId).Should().AllSatisfy(device =>
            device.Features.Any(feature => feature.Feature == DeviceFeature.ReceiverScreen)
                .Should().Be(device.Connection != DeviceCatalog.WiredConnection, device.Id));
    }

    [Theory]
    [InlineData(0xA866, DeviceFeature.Profiles)]
    [InlineData(0xA866, DeviceFeature.ButtonRemap)]
    [InlineData(0xA867, DeviceFeature.Profiles)]
    [InlineData(0xA867, DeviceFeature.ButtonRemap)]
    public void Catalog_BeastMiao_ProfilesAndButtonRemapEditableAfterHardwareValidation(int productId, DeviceFeature feature)
    {
        (DeviceCatalog.Find(WlMouseVendorId, (ushort)productId)?.Features ?? []).Should().Contain(new FeatureSupport(feature, FeatureState.Editable));
    }

    [Theory]
    [InlineData(DeviceFeature.Profiles, FeatureState.NotValidated)]
    [InlineData(DeviceFeature.Macros, FeatureState.Blocked)]
    [InlineData(DeviceFeature.Lighting, null)]
    public void StateOf_Feature_IsItsCatalogStateOrNullWhenUnlisted(DeviceFeature feature, FeatureState? expected)
    {
        DetectedDevice device = new(
            WlMouseVendorId, 0xA866, "WLMOUSE Beast Miao", DeviceKind.Mouse, DeviceSupport.Supported,
            [new(DeviceFeature.Profiles, FeatureState.NotValidated), new(DeviceFeature.Macros, FeatureState.Blocked)], []);

        device.StateOf(feature).Should().Be(expected);
    }

    [Fact]
    public void Catalog_EveryWlMouseModel_KeepsMacrosBlocked()
    {
        DeviceCatalog.All.Where(device => device.VendorId == WlMouseVendorId).Should().AllSatisfy(device =>
            device.Features.Should().Contain(new FeatureSupport(DeviceFeature.Macros, FeatureState.Blocked)));
    }
}
