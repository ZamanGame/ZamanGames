using ZamanGames.Core.Contracts;

namespace ZamanGames.Emulation.Adapters.Development;

/// <summary>DEVELOPMENT/TEST COMPONENT - simulates a running session. Not an emulator.</summary>
public sealed class TestLaunchSession : ILaunchSession
{
    private readonly TaskCompletionSource<bool> _running = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TestLaunchSession()
    {
        SessionId = Guid.NewGuid().ToString("N");
        State = LaunchState.Initializing;
        _running.SetResult(true);
        State = LaunchState.Running;
    }

    public string SessionId { get; }

    public LaunchState State { get; private set; }

    public event EventHandler<RuntimeEvent>? RuntimeEvent;

    public Task<bool> WaitForRunningAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        _running.Task;

    public ValueTask DisposeAsync()
    {
        State = LaunchState.Exited;
        RuntimeEvent?.Invoke(this, new RuntimeEvent(DateTimeOffset.UtcNow, RuntimeEventKind.Exited, "TEST_SESSION_EXITED", "Test session closed."));
        return ValueTask.CompletedTask;
    }
}
