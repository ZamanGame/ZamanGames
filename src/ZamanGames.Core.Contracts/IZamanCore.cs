namespace ZamanGames.Core.Contracts;

/// <summary>
/// The only surface the frontend uses to reach emulation. The frontend must never
/// reference an engine or an adapter directly.
/// </summary>
public interface IZamanCore
{
    string ApiVersion { get; }

    ICoreRegistry Registry { get; }

    /// <summary>
    /// Runs the full launch pipeline (validate game, resolve system, select core,
    /// check dependencies and storage, start the engine, confirm it is running).
    /// </summary>
    Task<GameLaunchResult> LaunchAsync(LaunchRequest request, CancellationToken cancellationToken = default);
}
