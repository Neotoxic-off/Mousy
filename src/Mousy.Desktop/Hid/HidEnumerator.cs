using Microsoft.Win32.SafeHandles;
using Mousy.Core;
using Windows.Win32;
using Windows.Win32.Devices.DeviceAndDriverInstallation;
using Windows.Win32.Devices.HumanInterfaceDevice;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace Mousy.Desktop.Hid;

/// <summary>Lists every present HID collection without reading any input report.</summary>
internal static class HidEnumerator
{
    private const int MaxProductStringBytes = 254;

    // HIDP_STATUS_SUCCESS from hidpi.h; CsWin32 does not expose it.
    private const int HidpStatusSuccess = 0x00110000;

    public static IReadOnlyList<HidInterfaceInfo> Enumerate()
    {
        PInvoke.HidD_GetHidGuid(out Guid hidGuid);
        return [.. GetInterfacePaths(hidGuid).Select(Describe).OfType<HidInterfaceInfo>()];
    }

    private static unsafe string[] GetInterfacePaths(Guid interfaceClass)
    {
        while (true)
        {
            CONFIGRET sizeResult = PInvoke.CM_Get_Device_Interface_List_Size(
                out uint length, interfaceClass, null, CM_GET_DEVICE_INTERFACE_LIST_FLAGS.CM_GET_DEVICE_INTERFACE_LIST_PRESENT);
            if (sizeResult != CONFIGRET.CR_SUCCESS)
            {
                throw new InvalidOperationException($"CM_Get_Device_Interface_List_Size failed for HID interfaces: {sizeResult}.");
            }

            char[] buffer = new char[length];
            fixed (char* bufferPointer = buffer)
            {
                CONFIGRET listResult = PInvoke.CM_Get_Device_Interface_List(
                    interfaceClass, null, bufferPointer, length, CM_GET_DEVICE_INTERFACE_LIST_FLAGS.CM_GET_DEVICE_INTERFACE_LIST_PRESENT);

                // A device plugged in between the two calls makes the list grow: ask for the size again.
                if (listResult == CONFIGRET.CR_BUFFER_SMALL)
                {
                    continue;
                }

                if (listResult != CONFIGRET.CR_SUCCESS)
                {
                    throw new InvalidOperationException($"CM_Get_Device_Interface_List failed for HID interfaces: {listResult}.");
                }
            }

            return new string(buffer).Split('\0', StringSplitOptions.RemoveEmptyEntries);
        }
    }

    private static HidInterfaceInfo? Describe(string path)
    {
        // Zero access rights: enough to read attributes and capabilities, even on the keyboard and
        // mouse collections Windows holds exclusively. Input is never read.
        using SafeFileHandle handle = PInvoke.CreateFile(
            path,
            0,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);

        // The device was unplugged since the list was taken: it no longer exists, so it is not listed.
        if (handle.IsInvalid)
        {
            return null;
        }

        HIDD_ATTRIBUTES attributes;
        if (!PInvoke.HidD_GetAttributes(handle, out attributes) || !TryGetCaps(handle, out HIDP_CAPS caps))
        {
            return null;
        }

        return new HidInterfaceInfo(
            path,
            attributes.VendorID,
            attributes.ProductID,
            InterfaceNumberOf(path),
            caps.UsagePage,
            caps.Usage,
            ProductNameOf(handle),
            caps.FeatureReportByteLength,
            attributes.VersionNumber,
            caps.InputReportByteLength,
            caps.OutputReportByteLength);
    }

    private static bool TryGetCaps(SafeFileHandle handle, out HIDP_CAPS caps)
    {
        caps = default;
        if (!PInvoke.HidD_GetPreparsedData(handle, out HidD_FreePreparsedDataSafeHandle preparsedData))
        {
            return false;
        }

        using (preparsedData)
        {
            PHIDP_PREPARSED_DATA pointer = new PHIDP_PREPARSED_DATA(preparsedData.DangerousGetHandle());
            return PInvoke.HidP_GetCaps(pointer, out caps).Value == HidpStatusSuccess;
        }
    }

    private static unsafe string ProductNameOf(SafeFileHandle handle)
    {
        char* buffer = stackalloc char[(MaxProductStringBytes / sizeof(char)) + 1];
        if (!PInvoke.HidD_GetProductString((HANDLE)handle.DangerousGetHandle(), buffer, MaxProductStringBytes))
        {
            return string.Empty;
        }

        return new string(buffer);
    }

    // Composite devices name each interface "...&mi_02#..." in the path; single-interface devices have none.
    private static int InterfaceNumberOf(string path)
    {
        int marker = path.IndexOf("&mi_", StringComparison.OrdinalIgnoreCase);
        if (marker < 0 || marker + 6 > path.Length)
        {
            return 0;
        }

        return int.TryParse(path.AsSpan(marker + 4, 2), System.Globalization.NumberStyles.HexNumber, null, out int number) ? number : 0;
    }
}
