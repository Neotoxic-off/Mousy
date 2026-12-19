using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Mousy.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace Mousy.Desktop.Hid;

/// <summary>Feature reports on one vendor-defined HID collection, opened shared so vendor apps keep working.</summary>
internal sealed class HidTransport : IHidTransport
{
    private readonly SafeFileHandle _handle;
    private readonly int _featureLength;
    private readonly string _path;

    private HidTransport(SafeFileHandle handle, int featureLength, string path)
    {
        _handle = handle;
        _featureLength = featureLength;
        _path = path;
    }

    public static HidTransport Open(HidInterfaceInfo collection)
    {
        ArgumentNullException.ThrowIfNull(collection);
        if (!collection.IsVendorDefined)
        {
            throw new ArgumentException($"HID collection {collection.Path} is not vendor-defined; keyboard and mouse input is never opened.", nameof(collection));
        }

        SafeFileHandle handle = PInvoke.CreateFile(
            collection.Path,
            (uint)(GENERIC_ACCESS_RIGHTS.GENERIC_READ | GENERIC_ACCESS_RIGHTS.GENERIC_WRITE),
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            throw new IOException($"Cannot open HID collection {collection.Path}: {Marshal.GetPInvokeErrorMessage(error)}");
        }

        return new HidTransport(handle, collection.FeatureReportLength, collection.Path);
    }

    public Task SetFeatureAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken)
    {
        if (report.Length > _featureLength)
        {
            throw new ArgumentException($"Feature report of {report.Length} bytes exceeds {_featureLength} on {_path}.", nameof(report));
        }

        byte[] buffer = new byte[_featureLength];
        report.CopyTo(buffer);
        return Task.Run(() => Call(PInvoke.HidD_SetFeature(_handle, buffer), "HidD_SetFeature"), cancellationToken);
    }

    public Task<byte[]> GetFeatureAsync(byte reportId, CancellationToken cancellationToken)
    {
        byte[] buffer = new byte[_featureLength];
        buffer[0] = reportId;
        return Task.Run(
            () =>
            {
                Call(PInvoke.HidD_GetFeature(_handle, buffer), "HidD_GetFeature");
                return buffer;
            },
            cancellationToken);
    }

    public void Dispose() => _handle.Dispose();

    private void Call(BOOLEAN succeeded, string function)
    {
        if (!succeeded)
        {
            throw new IOException($"{function} failed on {_path}: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastPInvokeError())}");
        }
    }
}
