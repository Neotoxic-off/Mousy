using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using Microsoft.Windows.Widgets.Providers;
using WinRT;

namespace Mousy.Desktop.Widgets;

[GeneratedComInterface]
[Guid("00000001-0000-0000-C000-000000000046")]
internal partial interface IClassFactory
{
    [PreserveSig]
    int CreateInstance(nint outer, in Guid interfaceId, out nint instance);

    [PreserveSig]
    int LockServer([MarshalAs(UnmanagedType.Bool)] bool shouldLock);
}

/// <summary>Hands the Widgets Board the provider living in this process.</summary>
[GeneratedComClass]
internal sealed partial class WidgetProviderFactory(IWidgetProvider provider) : IClassFactory
{
    private const int NoAggregation = unchecked((int)0x80040110);

    public int CreateInstance(nint outer, in Guid interfaceId, out nint instance)
    {
        instance = 0;
        if (outer != 0)
        {
            return NoAggregation;
        }

        nint inspectable = MarshalInspectable<IWidgetProvider>.FromManaged(provider);
        try
        {
            return Marshal.QueryInterface(inspectable, in interfaceId, out instance);
        }
        finally
        {
            Marshal.Release(inspectable);
        }
    }

    public int LockServer(bool shouldLock) => 0;
}

/// <summary>Registers the widget provider class object for the whole life of the process.</summary>
internal sealed partial class ComServer : IDisposable
{
    // Must match the CLSID in Package.appxmanifest (com:Class and CreateInstance ClassId).
    public static readonly Guid WidgetProviderClassId = new("7BED5EEF-C1CC-46D3-B29D-5B8412EA7382");

    private const uint LocalServer = 0x4;
    private const uint MultipleUse = 0x1;

    private readonly uint _cookie;
    private readonly nint _classObject;

    private ComServer(uint cookie, nint classObject)
    {
        _cookie = cookie;
        _classObject = classObject;
    }

    public static unsafe ComServer Register(IWidgetProvider provider)
    {
        StrategyBasedComWrappers wrappers = new StrategyBasedComWrappers();
        nint classObject = wrappers.GetOrCreateComInterfaceForObject(new WidgetProviderFactory(provider), CreateComInterfaceFlags.None);
        int result = CoRegisterClassObject(WidgetProviderClassId, classObject, LocalServer, MultipleUse, out uint cookie);
        if (result != 0)
        {
            Marshal.Release(classObject);
            Marshal.ThrowExceptionForHR(result);
        }

        return new ComServer(cookie, classObject);
    }

    public void Dispose()
    {
        _ = CoRevokeClassObject(_cookie);
        Marshal.Release(_classObject);
    }

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoRegisterClassObject(in Guid classId, nint unknown, uint context, uint flags, out uint cookie);

    [LibraryImport("ole32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial int CoRevokeClassObject(uint cookie);
}
