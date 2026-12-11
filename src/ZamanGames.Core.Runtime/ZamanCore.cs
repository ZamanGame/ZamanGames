using ZamanGames.Core.Contracts;

namespace ZamanGames.Core.Runtime;

/// <summary>
/// Zaman Core: the runtime the frontend talks to. Phase 0 implements the contract,
/// the registry and honest launch reporting. Dependency and storage validation
/// land in Phase 5 (see DEVELOPMENT_ROADMAP.md).
/// </summary>
public sealed class ZamanCore : IZamanCore
{
    private readonly Func<LaunchRequest, CancellationToken, Task<ILaunchSession>> _startEngine;

    public ZamanCore(
        ICoreRegistry registry,
        Func<LaunchRequest, CancellationToken, Task<ILaunchSession>> startEngine)
    {
        Registry = registry ?? throw new ArgumentNullException(nameof(registry));
        _startEngine = startEngine ?? throw new ArgumentNullException(nameof(startEngine));
    }

    public string ApiVersion => CoreContract.Version;

    public ICoreRegistry Registry { get; }

    public async Task<GameLaunchResult> LaunchAsync(
        LaunchRequest request,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        if (!File.Exists(request.GamePath))
        {
            return GameLaunchResult.Fail(LaunchFailure.InvalidGameFile, $"Game file not found: {request.GamePath}");
        }

        var candidates = Registry.FindForSystem(request.SystemId);
        if (candidates.Count == 0)
        {
            return GameLaunchResult.Fail(LaunchFailure.NoCompatibleCore, $"No core registered for system '{request.SystemId}'.");
        }

        foreach (var adapter in candidates)
        {
            var health = await adapter.CheckHealthAsync(cancellationToken).ConfigureAwait(false);
            if (!health.IsHealthy)
            {
                continue;
            }

            var session = await _startEngine(request, cancellationToken).ConfigureAwait(false);
            var running = await session.WaitForRunningAsync(TimeSpan.FromSeconds(30), cancellationToken)
                .ConfigureAwait(false);

            if (running)
            {
                return GameLaunchResult.Ok(session.SessionId);
            }

            await session.DisposeAsync().ConfigureAwait(false);
            return GameLaunchResult.Fail(
                LaunchFailure.EngineStartFailed,
                $"Core '{adapter.Descriptor.CoreId}' started but never reported running.");
        }

        return GameLaunchResult.Fail(
            LaunchFailure.CoreUnhealthy,
            $"Every core registered for '{request.SystemId}' failed its health check.");
    }
}
