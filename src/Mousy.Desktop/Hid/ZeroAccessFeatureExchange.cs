using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Mousy.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace Mousy.Desktop.Hid;

/// <summary>
/// Feature reports on a HID collection opened with zero access rights: Windows refuses ReadFile on such a handle, so
/// input reports (movements, clicks) can never be read. Each exchange holds a named mutex shared with the vendor's
/// software, so both never talk to the device at once. Keyboard collections are never opened.
/// </summary>
internal sealed class ZeroAccessFeatureExchange : IFeatureExchange
{
    private const ushort GenericDesktopPage = 0x01;
    private const ushort KeyboardUsage = 0x06;
    private static readonly TimeSpan LockTimeout = TimeSpan.FromMilliseconds(500);

    private readonly SafeFileHandle _handle;
    private readonly Mutex _sharedLock;
    private readonly int _featureLength;
    private readonly string _path;

    private ZeroAccessFeatureExchange(SafeFileHandle handle, Mutex sharedLock, int featureLength, string path)
    {
        _handle = handle;
        _sharedLock = sharedLock;
        _featureLength = featureLength;
        _path = path;
    }

    public static ZeroAccessFeatureExchange Open(HidInterfaceInfo collection, string lockName)
    {
        ArgumentNullException.ThrowIfNull(collection);
        if (collection.UsagePage == GenericDesktopPage && collection.Usage == KeyboardUsage)
        {
            throw new ArgumentException($"HID collection {collection.Path} is a keyboard; keyboards are never opened.", nameof(collection));
        }

        Mutex sharedLock = OpenLock(lockName);
        SafeFileHandle handle = PInvoke.CreateFile(
            collection.Path,
            0,
            FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
            null,
            FILE_CREATION_DISPOSITION.OPEN_EXISTING,
            0,
            null);
        if (handle.IsInvalid)
        {
            int error = Marshal.GetLastPInvokeError();
            handle.Dispose();
            sharedLock.Dispose();
            throw new IOException($"Cannot open HID collection {collection.Path}: {Marshal.GetPInvokeErrorMessage(error)}");
        }

        return new ZeroAccessFeatureExchange(handle, sharedLock, collection.FeatureReportLength, collection.Path);
    }

    public Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, TimeSpan replyDelay, CancellationToken cancellationToken)
    {
        if (report.Length > _featureLength)
        {
            throw new ArgumentException($"Feature report of {report.Length} bytes exceeds {_featureLength} on {_path}.", nameof(report));
        }

        byte[] buffer = new byte[_featureLength];
        report.CopyTo(buffer);
        return Task.Run(() => ExchangeHoldingLock(buffer, replyDelay), cancellationToken);
    }

    public void Dispose()
    {
        _handle.Dispose();
        _sharedLock.Dispose();
    }

    private static Mutex OpenLock(string lockName)
    {
        try
        {
            return new Mutex(initiallyOwned: false, lockName);
        }
        catch (UnauthorizedAccessException exception)
        {
            throw new IOException($"Cannot open the lock {lockName} shared with the vendor's software: {exception.Message}", exception);
        }
    }

    // A mutex belongs to the thread that took it, so the whole exchange runs synchronously on this one thread.
    private byte[]? ExchangeHoldingLock(byte[] buffer, TimeSpan replyDelay)
    {
        if (!TakeLock())
        {
            return null;
        }

        try
        {
            Call(PInvoke.HidD_SetFeature(_handle, buffer), "HidD_SetFeature");
            Thread.Sleep(TimeSpan.FromMilliseconds(Math.Ceiling(replyDelay.TotalMilliseconds)));
            byte reportId = buffer[0];
            Array.Clear(buffer);
            buffer[0] = reportId;
            Call(PInvoke.HidD_GetFeature(_handle, buffer), "HidD_GetFeature");
            return buffer;
        }
        finally
        {
            _sharedLock.ReleaseMutex();
        }
    }

    private bool TakeLock()
    {
        try
        {
            return _sharedLock.WaitOne(LockTimeout);
        }
        catch (AbandonedMutexException)
        {
            // Its last owner exited without releasing it; the wait still gave it to this thread.
            return true;
        }
    }

    private void Call(BOOLEAN succeeded, string function)
    {
        if (!succeeded)
        {
            throw new IOException($"{function} failed on {_path}: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastPInvokeError())}");
        }
    }
}
