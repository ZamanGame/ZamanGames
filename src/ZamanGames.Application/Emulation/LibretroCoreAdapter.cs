using ZamanGames.Core.Contracts;

namespace ZamanGames.Application.Emulation;

/// <summary>
/// A launch that is really running a core, headless: the core is initialised, the game is loaded
/// and frames are produced, but no frame is drawn and no sound is played yet. The state says
/// Running only after the core accepted the game, never because a launch was requested.
/// </summary>
public sealed class LibretroLaunchSession : ILaunchSession
{
    private readonly LibretroSession _session;
    private readonly string _gamePath;

    public LibretroLaunchSession(LibretroSession session, string gamePath)
    {
        _session = session;
        _gamePath = gamePath;
        SessionId = Guid.NewGuid().ToString("N");
    }

    public string SessionId { get; }

    public LaunchState State { get; private set; } = LaunchState.Initializing;

    public event EventHandler<RuntimeEvent>? RuntimeEvent;

    public Task<bool> WaitForRunningAsync(TimeSpan timeout, CancellationToken cancellationToken = default) =>
        Task.FromResult(State == LaunchState.Running);

    /// <summary>Runs the core for a number of frames and returns what it produced.</summary>
    public CoreRunResult RunFrames(int frames)
    {
        if (State != LaunchState.Running)
        {
            return new CoreRunResult(false, frames, 0, 0, 0, 0, "the session is not running");
        }

        var result = _session.Run(frames);
        if (!result.Loaded)
        {
            State = LaunchState.Failed;
            RuntimeEvent?.Invoke(this, new RuntimeEvent(DateTimeOffset.UtcNow, RuntimeEventKind.Error, "CORE_REFUSED_GAME", result.Error ?? "refused"));
        }

        return result;
    }

    /// <summary>Marks the session running once the core has accepted the game.</summary>
    public void MarkRunning() => State = LaunchState.Running;

    public ValueTask DisposeAsync()
    {
        _session.Dispose();
        State = LaunchState.Exited;
        RuntimeEvent?.Invoke(this, new RuntimeEvent(DateTimeOffset.UtcNow, RuntimeEventKind.Exited, "SESSION_EXITED", "the session was closed"));
        return ValueTask.CompletedTask;
    }
}

/// <summary>
/// Adapts one libretro core file to the core contract. Health is the probe's verdict: a core that
/// cannot answer the libretro API is unhealthy with the reason, and a launch is refused instead of
/// pretended. This adapter runs the core headless; a renderer and audio output are the next step,
/// so nothing here claims the game is visible yet.
/// </summary>
public sealed class LibretroCoreAdapter : ICoreAdapter
{
    private readonly string _corePath;
    private readonly string _workingDirectory;
    private readonly LibretroCoreProbe _probe;

    public LibretroCoreAdapter(
        string corePath,
        string workingDirectory,
        CoreDescriptor descriptor,
        LibretroCoreProbe? probe = null)
    {
        _corePath = corePath ?? throw new ArgumentNullException(nameof(corePath));
        _workingDirectory = workingDirectory ?? throw new ArgumentNullException(nameof(workingDirectory));
        Descriptor = descriptor ?? throw new ArgumentNullException(nameof(descriptor));
        _probe = probe ?? new LibretroCoreProbe();
    }

    public CoreDescriptor Descriptor { get; }

    public Task<CoreHealth> CheckHealthAsync(CancellationToken cancellationToken = default)
    {
        var probe = _probe.Probe(_corePath);
        return Task.FromResult(probe.IsVerified
            ? new CoreHealth(true)
            : new CoreHealth(false, probe.Status.ToString(), probe.Error));
    }

    public Task<ILaunchSession> LaunchAsync(LaunchRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!File.Exists(request.GamePath))
        {
            throw new FileNotFoundException("the game file does not exist", request.GamePath);
        }

        var probe = _probe.Probe(_corePath);
        if (!probe.IsVerified)
        {
            throw new InvalidOperationException($"the core is not healthy: {probe.Status} {probe.Error}");
        }

        var session = LibretroSession.Open(_corePath, _workingDirectory);
        var launch = new LibretroLaunchSession(session, request.GamePath);

        var started = session.Start(request.GamePath);
        if (!started.Loaded)
        {
            launch.DisposeAsync().AsTask().GetAwaiter().GetResult();
            throw new InvalidOperationException($"the core refused the game: {started.Error}");
        }

        launch.MarkRunning();
        return Task.FromResult<ILaunchSession>(launch);
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
