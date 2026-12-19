using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Mousy.Core;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Storage.FileSystem;

namespace Mousy.Desktop.Hid;

/// <summary>
/// Output and input reports on the vendor-defined collections of one device interface (Logitech HID++), opened shared
/// and overlapped. Windows gives each top-level collection its own path and a reply can come back on another collection
/// than its request (docs/protocols/logitech-hidpp.md section 3.1), so every collection is read. Async FileStream I/O on
/// an overlapped handle is WriteFile/ReadFile with an OVERLAPPED, and cancelling it calls CancelIoEx: that is how the
/// timeout ends a pending read.
/// </summary>
internal sealed class HidReportTransport : IHidReportTransport
{
    private readonly ReportCollection[] _collections;

    private HidReportTransport(ReportCollection[] collections) => _collections = collections;

    public static HidReportTransport Open(IReadOnlyList<HidInterfaceInfo> collections)
    {
        ArgumentNullException.ThrowIfNull(collections);
        if (collections.Count == 0 || !collections.Any(collection => collection.InputReportLength > 0))
        {
            throw new ArgumentException("A report transport needs at least one collection with input reports.", nameof(collections));
        }

        if (collections.FirstOrDefault(collection => !collection.IsVendorDefined) is { } notVendorDefined)
        {
            throw new ArgumentException($"HID collection {notVendorDefined.Path} is not vendor-defined; keyboard and mouse input is never opened.", nameof(collections));
        }

        List<ReportCollection> opened = [];
        foreach (HidInterfaceInfo collection in collections)
        {
            SafeFileHandle handle = PInvoke.CreateFile(
                collection.Path,
                (uint)(GENERIC_ACCESS_RIGHTS.GENERIC_READ | GENERIC_ACCESS_RIGHTS.GENERIC_WRITE),
                FILE_SHARE_MODE.FILE_SHARE_READ | FILE_SHARE_MODE.FILE_SHARE_WRITE,
                null,
                FILE_CREATION_DISPOSITION.OPEN_EXISTING,
                FILE_FLAGS_AND_ATTRIBUTES.FILE_FLAG_OVERLAPPED,
                null);
            if (handle.IsInvalid)
            {
                int error = Marshal.GetLastPInvokeError();
                handle.Dispose();
                opened.ForEach(open => open.Dispose());
                throw new IOException($"Cannot open HID collection {collection.Path}: {Marshal.GetPInvokeErrorMessage(error)}");
            }

            opened.Add(new ReportCollection(handle, collection));
        }

        return new HidReportTransport([.. opened]);
    }

    public async Task<byte[]?> ExchangeAsync(ReadOnlyMemory<byte> report, Func<byte[], bool> isReply, TimeSpan timeout, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isReply);
        ReportCollection target = _collections.FirstOrDefault(collection => collection.Info.OutputReportLength == report.Length)
            ?? throw new ArgumentException($"No collection takes {report.Length}-byte output reports.", nameof(report));

        // Replies to an earlier request that timed out must not pass for this one's.
        foreach (ReportCollection collection in _collections)
        {
            collection.DiscardQueuedInput();
        }

        using CancellationTokenSource timeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutSource.CancelAfter(timeout);
        try
        {
            await target.WriteAsync(report, timeoutSource.Token).ConfigureAwait(false);
            return await ReadReplyAsync(isReply, timeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            // The timeout cancelled the I/O: the device did not answer (asleep, out of range or an empty receiver slot).
            return null;
        }
    }

    public void Dispose()
    {
        foreach (ReportCollection collection in _collections)
        {
            collection.Dispose();
        }
    }

    private async Task<byte[]> ReadReplyAsync(Func<byte[], bool> isReply, CancellationToken cancellationToken)
    {
        using CancellationTokenSource stopListening = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        Task<byte[]>[] listeners =
            [.. _collections.Where(collection => collection.Info.InputReportLength > 0).Select(collection => collection.ListenAsync(isReply, stopListening.Token))];
        try
        {
            Task<byte[]> first = await Task.WhenAny(listeners).ConfigureAwait(false);
            return await first.ConfigureAwait(false);
        }
        finally
        {
            // No read may stay pending into the next exchange.
            await stopListening.CancelAsync().ConfigureAwait(false);
            await Task.WhenAll(listeners.Cast<Task>()).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    private sealed class ReportCollection : IDisposable
    {
        private readonly SafeFileHandle _handle;
        private readonly FileStream _stream;

        public ReportCollection(SafeFileHandle handle, HidInterfaceInfo info)
        {
            _handle = handle;

            // Buffer size 0: every read and write goes straight to ReadFile and WriteFile, one report each.
            _stream = new FileStream(handle, FileAccess.ReadWrite, bufferSize: 0, isAsync: true);
            Info = info;
        }

        public HidInterfaceInfo Info { get; }

        public void DiscardQueuedInput()
        {
            if (!PInvoke.HidD_FlushQueue(_handle))
            {
                throw new IOException($"HidD_FlushQueue failed on {Info.Path}: {Marshal.GetPInvokeErrorMessage(Marshal.GetLastPInvokeError())}");
            }
        }

        public ValueTask WriteAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken) => _stream.WriteAsync(report, cancellationToken);

        public async Task<byte[]> ListenAsync(Func<byte[], bool> isReply, CancellationToken cancellationToken)
        {
            while (true)
            {
                byte[] report = new byte[Info.InputReportLength];
                int read = await _stream.ReadAsync(report, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    throw new IOException($"HID collection {Info.Path} returned no input report.");
                }

                if (isReply(report))
                {
                    return report;
                }
            }
        }

        public void Dispose() => _stream.Dispose();
    }
}
