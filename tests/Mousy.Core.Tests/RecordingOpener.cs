using System.Collections.ObjectModel;
using Mousy.Core;

namespace Mousy.Core.Tests;

/// <summary>Records every collection a family opens and hands back an empty fake transport.</summary>
public sealed class RecordingOpener : IHidOpener
{
    public Collection<HidInterfaceInfo> Opened { get; } = [];

    public IHidTransport OpenFeature(HidInterfaceInfo collection)
    {
        Opened.Add(collection);
        return new FakeHidTransport();
    }

    public IHidReportTransport OpenReports(IReadOnlyList<HidInterfaceInfo> collections)
    {
        ArgumentNullException.ThrowIfNull(collections);
        foreach (HidInterfaceInfo collection in collections)
        {
            Opened.Add(collection);
        }

        return new FakeReportTransport();
    }

    public IFeatureExchange OpenFeatureWithoutAccess(HidInterfaceInfo collection, string lockName)
    {
        Opened.Add(collection);
        return new FakeFeatureExchange();
    }
}
