using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;

namespace ZamanGames.Application.Library;

/// <summary>
/// One line on a section screen: a game, or a console with how many games it holds. The numbers stay
/// numbers here so the screen can word them in the user's language.
/// </summary>
public sealed record SectionRow(string Title, int GameCount, string Detail, Guid? GameId);

/// <summary>What a section screen shows: the rows, the counts behind them, and whether it is empty.</summary>
public sealed record SectionContent(int GameCount, int ConsoleCount, IReadOnlyList<SectionRow> Rows)
{
    public bool IsEmpty => Rows.Count == 0;
}

/// <summary>
/// The two browsing sections that are not the library grid: the arcade cabinet list and the era
/// timeline. Both are built from the same game rows the library uses, so neither can show a game
/// the user does not have.
/// </summary>
public sealed class LibrarySectionService
{
    /// <summary>The catalog slug of the arcade system.</summary>
    public const string ArcadeSlug = "arcade";

    private readonly ZamanDbContext _db;

    public LibrarySectionService(ZamanDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    /// <summary>Arcade games, newest record first, with the file each one points at.</summary>
    public async Task<SectionContent> ArcadeAsync(CancellationToken cancellationToken = default)
    {
        var rows = await _db.Games
            .AsNoTracking()
            .Include(g => g.ConsoleSystem)
            .Where(g => g.ConsoleSystem != null && g.ConsoleSystem.Slug == ArcadeSlug)
            .OrderBy(g => g.Title)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var games = rows
            .Select(g => new SectionRow(
                g.Title,
                1,
                g.FilePath,
                g.Id))
            .ToList();

        return new SectionContent(games.Count, 0, games);
    }

    /// <summary>
    /// The library as a timeline: every console that has games, in the catalog's own order, with
    /// how many games it holds and the first few titles. A console with no games is not listed.
    /// </summary>
    public async Task<SectionContent> EraAsync(CancellationToken cancellationToken = default)
    {
        var games = await _db.Games
            .AsNoTracking()
            .Include(g => g.ConsoleSystem)
            .Where(g => g.ConsoleSystem != null)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // Group by the console's id, not by the entity: two tracked instances of the same console
        // are not the same object, and grouping by reference gives one group per game.
        var bySystem = games
            .GroupBy(g => g.ConsoleSystemId)
            .Select(group => new
            {
                System = group.First().ConsoleSystem!,
                Games = group.ToList(),
            })
            .OrderBy(entry => entry.System.SortOrder)
            .ThenBy(entry => entry.System.NameEn, StringComparer.Ordinal)
            .ToList();

        var rows = new List<SectionRow>();
        foreach (var group in bySystem)
        {
            var titles = group.Games
                .OrderBy(g => g.Title, StringComparer.Ordinal)
                .Select(g => g.Title)
                .ToList();
            var shown = string.Join(" · ", titles.Take(4));
            var more = titles.Count > 4 ? $" +{titles.Count - 4}" : string.Empty;

            rows.Add(new SectionRow(
                group.System.NameEn,
                titles.Count,
                shown + more,
                null));
        }

        return new SectionContent(games.Count, bySystem.Count, rows);
    }
}
