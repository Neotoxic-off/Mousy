using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.Messaging;
using Microsoft.Windows.Widgets.Providers;
using Mousy.Desktop.Devices;
using Mousy.Desktop.ViewModels;

namespace Mousy.Desktop.Widgets;

/// <summary>Windows 11 Widgets Board card: lists the keyboards and mice and their support status.</summary>
internal sealed partial class DevicesWidgetProvider : IWidgetProvider, IRecipient<DevicesChangedMessage>
{
    private const string RefreshVerb = "refresh";

    private readonly DeviceService _devices;
    private readonly IMessenger _messenger;
    private readonly Lock _gate = new();
    private readonly HashSet<string> _widgetIds = [];
    private readonly string _template = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Widgets", "DevicesCard.json"));

    public DevicesWidgetProvider(DeviceService devices, IMessenger messenger)
    {
        _devices = devices;
        _messenger = messenger;
        messenger.Register(this);

        // Widgets pinned before this process started; null when none is pinned.
        WidgetInfo[]? pinned = WidgetManager.GetDefault().GetWidgetInfos();
        foreach (WidgetInfo info in pinned ?? [])
        {
            _ = _widgetIds.Add(info.WidgetContext.Id);
        }
    }

    public void Receive(DevicesChangedMessage message) => UpdateAll();

    public void CreateWidget(WidgetContext widgetContext)
    {
        ArgumentNullException.ThrowIfNull(widgetContext);
        lock (_gate)
        {
            _ = _widgetIds.Add(widgetContext.Id);
        }

        Update(widgetContext.Id);
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        lock (_gate)
        {
            _ = _widgetIds.Remove(widgetId);
        }
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs)
    {
        ArgumentNullException.ThrowIfNull(actionInvokedArgs);

        // Any process of this user can call the provider: only known verbs do anything.
        if (actionInvokedArgs.Verb == RefreshVerb)
        {
            _ = _devices.RefreshAsync(CancellationToken.None);
        }
    }

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs)
    {
        ArgumentNullException.ThrowIfNull(contextChangedArgs);
        Update(contextChangedArgs.WidgetContext.Id);
    }

    public void Activate(WidgetContext widgetContext)
    {
        ArgumentNullException.ThrowIfNull(widgetContext);
        _ = _devices.RefreshAsync(CancellationToken.None);
    }

    public void Deactivate(string widgetId)
    {
    }

    private void UpdateAll()
    {
        string[] ids;
        lock (_gate)
        {
            ids = [.. _widgetIds];
        }

        foreach (string id in ids)
        {
            Update(id);
        }
    }

    private void Update(string widgetId)
    {
        WidgetUpdateRequestOptions options = new WidgetUpdateRequestOptions(widgetId)
        {
            Template = _template,
            Data = CardData(_devices.Snapshots),
        };
        WidgetManager.GetDefault().UpdateWidget(options);
    }

    private string CardData(IReadOnlyList<DeviceSnapshot> devices)
    {
        JsonArray rows = new JsonArray();
        foreach (DeviceViewModel row in devices.Select(snapshot => new DeviceViewModel(snapshot, _messenger)))
        {
            rows.Add(new JsonObject { ["name"] = row.Name, ["kind"] = row.KindLabel, ["status"] = row.Status, ["details"] = row.Details });
        }

        JsonObject data = new JsonObject { ["devices"] = rows, ["isEmpty"] = devices.Count == 0 };
        return data.ToJsonString(JsonSerializerOptions.Default);
    }
}
