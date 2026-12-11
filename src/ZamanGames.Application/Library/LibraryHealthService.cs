using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

public sealed record MissingFileReport(int Checked, int Missing, IReadOnlyList<Guid> MissingGameIds);

/// <summary>
/// Checks that the files the library points at still exist, and re-attaches a game to a new path.
/// A missing file never deletes a library row: it only changes the status, so the user's metadata,
/// favorites and history survive a moved or unplugged drive.
/// </summary>
public sealed class LibraryHealthService
{
    private readonly ZamanDbContext _db;

    public LibraryHealthService(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<MissingFileReport> CheckAsync(CancellationToken cancellationToken = default)
    {
        var games = await _db.Games.ToListAsync(cancellationToken).ConfigureAwait(false);
        var missing = new List<Guid>();

        foreach (var game in games)
        {
            var exists = File.Exists(game.FilePath);
            var newStatus = exists ? GameStatus.Ok : GameStatus.MissingFile;

            if (game.Status != newStatus)
            {
                game.Status = newStatus;
            }

            if (exists)
            {
                var length = new FileInfo(game.FilePath).Length;
                if (game.FileSizeBytes != length)
                {
                    game.FileSizeBytes = length;
                }
            }
            else
            {
                missing.Add(game.Id);
            }
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new MissingFileReport(games.Count, missing.Count, missing);
    }

    /// <summary>
    /// Looks for a game's file in the other tracked roots. This is the external-drive case: the
    /// drive comes back under another letter (or a folder was moved), and the file is still there
    /// under the same name. A candidate must match the name and, when the size is known, the size
    /// too, so a same-named different game is never offered.
    /// </summary>
    public async Task<IReadOnlyList<string>> FindInOtherRootsAsync(
        Guid gameId,
        CancellationToken cancellationToken = default)
    {
        var game = await _db.Games.FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return Array.Empty<string>();
        }

        var fileName = Path.GetFileName(game.FilePath);
        if (string.IsNullOrEmpty(fileName))
        {
            return Array.Empty<string>();
        }

        var roots = await _db.StorageLocations
            .Where(s => s.Kind == StorageKind.Games)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var candidates = new List<string>();
        foreach (var root in roots)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(root.Path))
            {
                continue;
            }

            try
            {
                foreach (var path in Directory.EnumerateFiles(root.Path, fileName, SearchOption.AllDirectories))
                {
                    if (string.Equals(Path.GetFullPath(path), Path.GetFullPath(game.FilePath), StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var length = new FileInfo(path).Length;
                    if (game.FileSizeBytes > 0 && length != game.FileSizeBytes)
                    {
                        continue;
                    }

                    candidates.Add(path);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // An unreadable root is not an answer; the caller still sees the other roots.
            }
        }

        return candidates;
    }

    /// <summary>Points a game at a new file. Returns false and changes nothing if the file is absent.</summary>
    public async Task<bool> RelocateAsync(Guid gameId, string newPath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(newPath);

        if (!File.Exists(newPath))
        {
            return false;
        }

        var game = await _db.Games.FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return false;
        }

        game.FilePath = Path.GetFullPath(newPath);
        game.FileSizeBytes = new FileInfo(newPath).Length;
        game.FileFormat = Path.GetExtension(newPath).TrimStart('.').ToLowerInvariant();
        game.Status = GameStatus.Ok;

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}

public enum LibrarySort
{
    TitleAscending = 0,
    TitleDescending = 1,
    Console = 2,
    RecentlyPlayed = 3,
}

public static class LibraryOrdering
{
    public static IEnumerable<ScannedGame> Apply(IEnumerable<ScannedGame> games, LibrarySort sort) => sort switch
    {
        LibrarySort.TitleDescending => games.OrderByDescending(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
        LibrarySort.Console => games.OrderBy(g => g.ConsoleSlug ?? "zzz", StringComparer.OrdinalIgnoreCase)
            .ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
        _ => games.OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
    };
}
