namespace Mousy.Core;

/// <summary>Feature-report I/O on one vendor-defined HID collection. Every report starts with its report ID.</summary>
public interface IHidTransport : IDisposable
{
    Task SetFeatureAsync(ReadOnlyMemory<byte> report, CancellationToken cancellationToken);

    Task<byte[]> GetFeatureAsync(byte reportId, CancellationToken cancellationToken);
}

public enum CommandKind
{
    Read,
    Write,
    Forbidden,
}

/// <summary>Tells, for one device protocol, what an outgoing report does. Unknown commands must be Forbidden.</summary>
public interface ICommandPolicy
{
    CommandKind Classify(ReadOnlySpan<byte> report);
}

public sealed class CommandRejectedException : InvalidOperationException
{
    public CommandRejectedException()
    {
    }

    public CommandRejectedException(string message)
        : base(message)
    {
    }

    public CommandRejectedException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

public sealed class DeviceNotRespondingException : IOException
{
    public DeviceNotRespondingException()
    {
    }

    public DeviceNotRespondingException(string message)
        : base(message)
    {
    }

    public DeviceNotRespondingException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
