using Mousy.Core;

namespace Mousy.Desktop.Hid;

/// <summary>The app's way of opening HID collections for the protocol families.</summary>
internal sealed class HidOpener : IHidOpener
{
    public IHidTransport OpenFeature(HidInterfaceInfo collection) => HidTransport.Open(collection);

    public IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections) => HidReportTransport.Open(collections);

    public IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName) => ZeroAccessFeatureExchange.Open(collection, lockName);
}
