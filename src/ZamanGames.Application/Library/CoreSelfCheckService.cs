using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Diagnostics;
using ZamanGames.Application.Emulation;
using ZamanGames.Database;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>One core that should prove itself on this machine, and the game it will use.</summary>
public sealed record CoreSelfCheckStep(string CorePath, string CoreId, string ConsoleSlug, string GameTitle, string RomPath);

/// <summary>What one self-check decided.</summary>
public sealed record CoreSelfCheckResult(CoreSelfCheckStep Step, int ExitCode, bool Passed)
{
    public string Reason => Passed
        ? $"{Step.CoreId} proved itself on {Step.ConsoleSlug} with {Step.GameTitle}"
        : $"{Step.CoreId} failed on this machine with exit code {ExitCode}";
}

/// <summary>
/// Proves the installed cores on the machine the app is running on, once each, using the user's own
/// games: a console is only «مدعوم» on a Windows machine from a session that really ran there. A
/// core that already has a native Windows row is skipped, so this never repeats.
/// </summary>
public sealed class CoreSelfCheckService
{
    private readonly ZamanDbContext _db;

    public CoreSelfCheckService(ZamanDbContext db) => _db = db;

    /// <summary>The cores worth checking: installed, mapped to a console with a game on disk, and
    /// with no native Windows proof yet. One step per console, first game by title.</summary>
    public async Task<IReadOnlyList<CoreSelfCheckStep>> PlanAsync(
        string coresRoot,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(coresRoot) || !Directory.Exists(coresRoot))
        {
            return Array.Empty<CoreSelfCheckStep>();
        }

        var proved = await _db.CoreVerifications
            .Where(v => v.Environment == VerificationEnvironment.WindowsNative)
            .Select(v => v.ConsoleSystemId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var consoles = await _db.ConsoleSystems.ToListAsync(cancellationToken).ConfigureAwait(false);
        var games = await _db.Games
            .Where(g => g.Status == GameStatus.Ok)
            .OrderBy(g => g.Title)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var steps = new List<CoreSelfCheckStep>();
        var seenConsoles = new HashSet<int>();

        foreach (var file in Directory.GetFiles(coresRoot).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var coreId = CoreOptionDefaults.CoreIdFromPath(file);
            foreach (var slug in CoreDiscoveryService.SystemsFor(coreId))
            {
                var console = consoles.FirstOrDefault(c => string.Equals(c.Slug, slug, StringComparison.OrdinalIgnoreCase));
                if (console is null || proved.Contains(console.Id) || !seenConsoles.Add(console.Id))
                {
                    continue;
                }

                var game = games.FirstOrDefault(g => g.ConsoleSystemId == console.Id && File.Exists(g.FilePath));
                if (game is null)
                {
                    continue;
                }

                steps.Add(new CoreSelfCheckStep(file, coreId, console.Slug, game.Title, game.FilePath));
            }
        }

        return steps;
    }

    /// <summary>
    /// Runs one step through the caller's runner and keeps the outcome. A slow machine is given the
    /// caller's full timeout: taking long is not the same as failing, and only a non-zero exit code
    /// (or the timeout itself) is a failure.
    /// </summary>
    public async Task<CoreSelfCheckResult> RunAsync(
        CoreSelfCheckStep step,
        Func<CoreSelfCheckStep, CancellationToken, Task<int>> run,
        CancellationToken cancellationToken = default)
    {
        var exitCode = await run(step, cancellationToken).ConfigureAwait(false);
        return new CoreSelfCheckResult(step, exitCode, exitCode == 0);
    }
}
