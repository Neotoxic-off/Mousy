using Mousy.Core;

namespace Mousy.Core.Tests;

public sealed class GuardedTransportTests
{
    private static readonly byte[] ReadCommand = [0x05, 0x01];
    private static readonly byte[] WriteCommand = [0x05, 0x02];
    private static readonly byte[] ForbiddenCommand = [0x05, 0xEE];

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetFeatureAsync_ReadCommand_ReachesDevice(bool writesEnabled)
    {
        using FakeHidTransport inner = new FakeHidTransport();
        using GuardedTransport transport = new GuardedTransport(inner, new ByteCommandPolicy(), writesEnabled);

        await transport.SetFeatureAsync(ReadCommand, TestContext.Current.CancellationToken);

        inner.Sent.Should().ContainSingle().Which.Should().Equal(ReadCommand);
    }

    [Fact]
    public async Task SetFeatureAsync_WriteCommandWithWritesEnabled_ReachesDevice()
    {
        using FakeHidTransport inner = new FakeHidTransport();
        using GuardedTransport transport = new GuardedTransport(inner, new ByteCommandPolicy(), writesEnabled: true);

        await transport.SetFeatureAsync(WriteCommand, TestContext.Current.CancellationToken);

        inner.Sent.Should().ContainSingle().Which.Should().Equal(WriteCommand);
    }

    [Fact]
    public async Task SetFeatureAsync_WriteCommandWithWritesDisabled_ThrowsAndSendsNothing()
    {
        using FakeHidTransport inner = new FakeHidTransport();
        using GuardedTransport transport = new GuardedTransport(inner, new ByteCommandPolicy(), writesEnabled: false);

        Func<Task> act = () => transport.SetFeatureAsync(WriteCommand, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>()
            .WithMessage("Writes are disabled: this device has not been validated on real hardware.");
        inner.Sent.Should().BeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SetFeatureAsync_ForbiddenCommand_ThrowsAndSendsNothing(bool writesEnabled)
    {
        using FakeHidTransport inner = new FakeHidTransport();
        using GuardedTransport transport = new GuardedTransport(inner, new ByteCommandPolicy(), writesEnabled);

        Func<Task> act = () => transport.SetFeatureAsync(ForbiddenCommand, TestContext.Current.CancellationToken);

        await act.Should().ThrowExactlyAsync<CommandRejectedException>()
            .WithMessage("Command 05EE is not in the device allowlist.");
        inner.Sent.Should().BeEmpty();
    }

    private sealed class ByteCommandPolicy : ICommandPolicy
    {
        public CommandKind Classify(ReadOnlySpan<byte> report) => report[1] switch
        {
            0x01 => CommandKind.Read,
            0x02 => CommandKind.Write,
            _ => CommandKind.Forbidden,
        };
    }
}
