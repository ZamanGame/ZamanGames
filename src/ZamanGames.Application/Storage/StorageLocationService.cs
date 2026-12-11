using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Storage;

/// <summary>Outcome of trying to track a folder. Every case is reported, none throws.</summary>
public enum StorageAddResult
{
    Added = 0,
    EmptyPath = 1,
    NotADirectory = 2,
    AlreadyTracked = 3,
}

/// <summary>A tracked root as the UI needs it.</summary>
public sealed record StorageRootInfo(
    Guid Id,
    string Path,
    StorageKind Kind,
    bool IsPrimary,
    bool IsAvailable,
    int Priority,
    DateTimeOffset? LastCheckedAt,
    int GameCount);

/// <summary>How many roots exist, how many are reachable right now, how many are not.</summary>
public sealed record StorageCheckSummary(int Total, int Available, int Unavailable);

/// <summary>What one pass over every games root did.</summary>
public sealed record StorageScanSummary(
    int Roots,
    int Added,
    int Duplicates,
    int Unsupported,
    IReadOnlyList<string> UnavailableRoots);

/// <summary>
/// The library can live on more than one root: an internal disk, a second drive, a USB disk that
/// comes and goes. A root is never deleted from the database because its drive is unplugged; it is
/// marked unavailable instead, so the games that live on it keep their records and come back the
/// moment the drive is back. This service owns that bookkeeping and the scan across all roots.
/// </summary>
public sealed class StorageLocationService
{
    private readonly ZamanDbContext _db;
    private readonly GameFileScanner _scanner;

    public StorageLocationService(ZamanDbContext db, GameFileScanner? scanner = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _scanner = scanner ?? new GameFileScanner();
    }

    /// <summary>Roots of the given kind, primary first, then by the order the user added them.</summary>
    public async Task<IReadOnlyList<StorageRootInfo>> ListAsync(
        StorageKind kind = StorageKind.Games,
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.StorageLocations
            .Where(s => s.Kind == kind)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var paths = await _db.Games
            .Select(g => g.FilePath)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows
            .OrderByDescending(s => s.IsPrimary)
            .ThenBy(s => s.Priority)
            .ThenBy(s => s.Path, StringComparer.OrdinalIgnoreCase)
            .Select(s => ToInfo(s, kind == StorageKind.Games ? CountUnder(paths, s.Path) : 0))
            .ToList();
    }

    public async Task<StorageAddResult> AddAsync(
        string? path,
        StorageKind kind = StorageKind.Games,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return StorageAddResult.EmptyPath;
        }

        string full;
        try
        {
            full = Path.GetFullPath(path.Trim());
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            return StorageAddResult.NotADirectory;
        }

        if (!Directory.Exists(full))
        {
            return StorageAddResult.NotADirectory;
        }

        var existing = await _db.StorageLocations
            .Where(s => s.Kind == kind)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (existing.Any(s => string.Equals(Normalize(s.Path), Normalize(full), StringComparison.OrdinalIgnoreCase)))
        {
            return StorageAddResult.AlreadyTracked;
        }

        _db.StorageLocations.Add(new StorageLocation
        {
            Kind = kind,
            Path = full,
            IsPrimary = existing.Count == 0,
            IsAvailable = true,
            Priority = existing.Count == 0 ? 0 : existing.Max(s => s.Priority) + 1,
            LastCheckedAt = DateTimeOffset.UtcNow,
        });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return StorageAddResult.Added;
    }

    /// <summary>
    /// Stops tracking a root. The games it imported stay in the library; nothing is deleted from
    /// disk and no game row is removed, because losing a root must never lose the records.
    /// </summary>
    public async Task<bool> RemoveAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await _db.StorageLocations
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return false;
        }

        var wasPrimary = row.IsPrimary;
        var kind = row.Kind;
        _db.StorageLocations.Remove(row);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        if (wasPrimary)
        {
            var next = await _db.StorageLocations
                .Where(s => s.Kind == kind)
                .OrderBy(s => s.Priority)
                .FirstOrDefaultAsync(cancellationToken)
                .ConfigureAwait(false);

            if (next is not null)
            {
                next.IsPrimary = true;
                await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            }
        }

        return true;
    }

    /// <summary>Exactly one root of a kind is primary; setting one clears the others.</summary>
    public async Task<bool> SetPrimaryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = await _db.StorageLocations
            .FirstOrDefaultAsync(s => s.Id == id, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            return false;
        }

        var siblings = await _db.StorageLocations
            .Where(s => s.Kind == row.Kind)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        foreach (var sibling in siblings)
        {
            sibling.IsPrimary = sibling.Id == row.Id;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    /// <summary>Re-reads every root from disk and records what is reachable now.</summary>
    public async Task<StorageCheckSummary> CheckAsync(
        StorageKind kind = StorageKind.Games,
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.StorageLocations
            .Where(s => s.Kind == kind)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var now = DateTimeOffset.UtcNow;
        foreach (var row in rows)
        {
            row.IsAvailable = Directory.Exists(row.Path);
            row.LastCheckedAt = now;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        var available = rows.Count(r => r.IsAvailable);
        return new StorageCheckSummary(rows.Count, available, rows.Count - available);
    }

    /// <summary>
    /// Scans every reachable games root and imports what it finds. Unreachable roots are reported
    /// back, not treated as empty: an unplugged drive is not a library of zero games.
    /// </summary>
    public async Task<StorageScanSummary> ScanAllAsync(
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var rows = await _db.StorageLocations
            .Where(s => s.Kind == StorageKind.Games)
            .OrderByDescending(s => s.IsPrimary)
            .ThenBy(s => s.Priority)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var importer = new GameLibraryImporter(_db);
        var added = 0;
        var duplicates = 0;
        var unsupported = 0;
        var scanned = 0;
        var unavailable = new List<string>();

        foreach (var row in rows)
        {
            cancellationToken.ThrowIfCancellationRequested();

            if (!Directory.Exists(row.Path))
            {
                row.IsAvailable = false;
                row.LastCheckedAt = DateTimeOffset.UtcNow;
                unavailable.Add(row.Path);
                continue;
            }

            row.IsAvailable = true;
            row.LastCheckedAt = DateTimeOffset.UtcNow;

            var scan = await _scanner
                .ScanAsync(new[] { row.Path }, progress, cancellationToken)
                .ConfigureAwait(false);
            var summary = await importer.ImportAsync(scan, cancellationToken).ConfigureAwait(false);

            added += summary.Added;
            duplicates += summary.Duplicates;
            unsupported += summary.Unsupported;
            scanned++;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new StorageScanSummary(scanned, added, duplicates, unsupported, unavailable);
    }

    private static StorageRootInfo ToInfo(StorageLocation s, int gameCount) =>
        new(s.Id, s.Path, s.Kind, s.IsPrimary, s.IsAvailable, s.Priority, s.LastCheckedAt, gameCount);

    /// <summary>
    /// Games whose file sits under this root. The trailing separator matters: a root at
    /// <c>/games</c> must not claim a file under <c>/games-extra</c>.
    /// </summary>
    private static int CountUnder(IReadOnlyCollection<string> gamePaths, string root)
    {
        var prefix = Normalize(root) + Path.DirectorySeparatorChar;
        return gamePaths.Count(p =>
            p.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
            || string.Equals(Normalize(p), Normalize(root), StringComparison.OrdinalIgnoreCase));
    }

    private static string Normalize(string path) =>
        path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
}
