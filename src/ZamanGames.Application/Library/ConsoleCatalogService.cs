using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>One system as the console screen shows it.</summary>
public sealed record ConsoleRow(
    int Id,
    string Slug,
    string Name,
    string Manufacturer,
    SupportStatus Status,
    int GameCount);

/// <summary>
/// The console screen reads the catalog the app seeded and counts how many library games each
/// system holds. The status comes straight from the catalog: a system is only "supported" when a
/// real core runs it, so the screen never promises more than the app can do.
/// </summary>
public sealed class ConsoleCatalogService
{
    private readonly ZamanDbContext _db;

    public ConsoleCatalogService(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    /// <summary>Every known system in the owner's order, with its library count.</summary>
    public async Task<IReadOnlyList<ConsoleRow>> ListAsync(CancellationToken cancellationToken = default)
    {
        var systems = await _db.ConsoleSystems
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Id)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var counts = await _db.Games
            .GroupBy(g => g.ConsoleSystemId)
            .Select(g => new { ConsoleId = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var byConsole = counts.ToDictionary(c => c.ConsoleId, c => c.Count);

        return systems
            .Select(s => new ConsoleRow(
                s.Id,
                s.Slug,
                s.NameAr,
                s.Manufacturer,
                s.SupportStatus,
                byConsole.TryGetValue(s.Id, out var count) ? count : 0))
            .ToList();
    }

    /// <summary>Systems that actually hold games in this library.</summary>
    public async Task<int> CountWithGamesAsync(CancellationToken cancellationToken = default) =>
        await _db.Games
            .Select(g => g.ConsoleSystemId)
            .Distinct()
            .CountAsync(cancellationToken)
            .ConfigureAwait(false);
}
