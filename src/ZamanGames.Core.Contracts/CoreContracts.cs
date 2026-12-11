namespace ZamanGames.Core.Contracts;

/// <summary>
/// Version of the frontend-to-core and core-to-adapter contract.
/// Bumped only with a documented migration; see CORE_INTEGRATION_GUIDE.md.
/// </summary>
public static class CoreContract
{
    public const string Version = "1.0";
}

/// <summary>How an engine is hosted behind its adapter.</summary>
public enum CoreIntegrationKind
{
    /// <summary>Managed implementation hosted inside Zaman Core (original or fully managed engine).</summary>
    InProcessManaged = 0,

    /// <summary>libretro-compatible native core loaded by the Zaman native host.</summary>
    LibretroNative = 1,

    /// <summary>Separate engine process driven through a process adapter.</summary>
    ProcessAdapter = 2,

    /// <summary>Development/test adapter. Never a real emulator and never shipped as one.</summary>
    TestAdapter = 99,
}

/// <summary>What a core is, what it runs, and where it came from.</summary>
public sealed record CoreDescriptor(
    string CoreId,
    string DisplayName,
    string Version,
    CoreIntegrationKind Kind,
    IReadOnlyList<string> SystemIds,
    IReadOnlyList<string> FileExtensions,
    string? LicenseName = null,
    string? SourceUrl = null);

/// <summary>Health of an installed core, checked without launching a game.</summary>
public sealed record CoreHealth(bool IsHealthy, string? ReasonCode = null, string? Detail = null);

/// <summary>Everything an adapter needs to start one game.</summary>
public sealed record LaunchRequest(
    string GameId,
    string GamePath,
    string SystemId,
    string CoreProfileId,
    string SaveDirectory,
    string StateDirectory,
    IReadOnlyDictionary<string, string> Options);

public enum LaunchState
{
    Pending = 0,
    Initializing = 1,
    Running = 2,
    Exited = 3,
    Failed = 4,
}

public enum RuntimeEventKind
{
    Info = 0,
    Warning = 1,
    Error = 2,
    Exited = 3,
}

/// <summary>One runtime event reported by an engine while a game runs.</summary>
public sealed record RuntimeEvent(DateTimeOffset At, RuntimeEventKind Kind, string Code, string Message);

/// <summary>
/// A running (or failed) launch. <see cref="State"/> must reflect the engine's
/// real state, never the mere fact that a process was requested.
/// </summary>
public interface ILaunchSession : IAsyncDisposable
{
    string SessionId { get; }
    LaunchState State { get; }
    event EventHandler<RuntimeEvent>? RuntimeEvent;

    /// <summary>Waits until the engine reports it is really running.</summary>
    Task<bool> WaitForRunningAsync(TimeSpan timeout, CancellationToken cancellationToken = default);
}

/// <summary>A single engine behind a stable contract.</summary>
public interface ICoreAdapter : IAsyncDisposable
{
    CoreDescriptor Descriptor { get; }
    Task<CoreHealth> CheckHealthAsync(CancellationToken cancellationToken = default);
    Task<ILaunchSession> LaunchAsync(LaunchRequest request, CancellationToken cancellationToken = default);
}

/// <summary>Registry of installed cores and the selection rules over them.</summary>
public interface ICoreRegistry
{
    IReadOnlyCollection<CoreDescriptor> Cores { get; }
    void Register(ICoreAdapter adapter);
    bool Unregister(string coreId);
    IReadOnlyList<ICoreAdapter> FindForSystem(string systemId);
}

public enum LaunchFailure
{
    None = 0,
    UnknownGame = 1,
    InvalidGameFile = 2,
    UnknownSystem = 3,
    NoCompatibleCore = 4,
    CoreUnhealthy = 5,
    MissingBiosOrFirmware = 6,
    StorageUnavailable = 7,
    EngineStartFailed = 8,
}

/// <summary>Result of a launch request. Success means the engine is really running.</summary>
public sealed record GameLaunchResult(
    bool Started,
    LaunchFailure Failure,
    string? Detail,
    string? SessionId)
{
    public static GameLaunchResult Ok(string sessionId) => new(true, LaunchFailure.None, null, sessionId);

    public static GameLaunchResult Fail(LaunchFailure failure, string detail) =>
        new(false, failure, detail, null);
}
