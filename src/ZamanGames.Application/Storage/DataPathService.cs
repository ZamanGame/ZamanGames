using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Application.Storage;

/// <summary>The three folders whose location the user is allowed to move.</summary>
public enum DataPathKind
{
    Cores = 0,
    System = 1,
    Backups = 2,
}

/// <summary>Every outcome of asking to move a folder. Nothing throws at the user.</summary>
public enum DataPathChangeResult
{
    Changed = 0,
    Moved = 1,
    Reset = 2,
    EmptyPath = 3,
    NotAbsolute = 4,
    SameAsCurrent = 5,
    TargetNotEmpty = 6,
    MoveFailed = 7,
}

public sealed record DataPathInfo(
    DataPathKind Kind,
    string CurrentPath,
    string DefaultPath,
    bool IsOverridden,
    int EntryCount);

/// <summary>
/// The default folders, in one place. The application layer owns them so the service and the UI
/// cannot disagree about where a folder would live if the user never moved it.
/// </summary>
public static class ZamanDataPaths
{
    public static string DataRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZamanGames");

    public static string DefaultFor(DataPathKind kind) => kind switch
    {
        DataPathKind.Cores => Path.Combine(DataRoot, "cores"),
        DataPathKind.System => Path.Combine(DataRoot, "system"),
        DataPathKind.Backups => Path.Combine(DataRoot, "backups"),
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };

    public static string SettingKey(DataPathKind kind) => kind switch
    {
        DataPathKind.Cores => "paths.cores",
        DataPathKind.System => "paths.system",
        DataPathKind.Backups => "paths.backups",
        _ => throw new ArgumentOutOfRangeException(nameof(kind)),
    };
}

/// <summary>
/// Moves a data folder and remembers where it went. A setting that only stores a string would be a
/// decorative control, so this one carries the files across and refuses when it cannot finish, rather
/// than leaving the library pointing at a folder that holds nothing.
/// </summary>
public sealed class DataPathService
{
    private readonly ZamanDbContext _db;

    public DataPathService(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<DataPathInfo>> ListAsync(CancellationToken cancellationToken = default)
    {
        var stored = await StoredAsync(cancellationToken).ConfigureAwait(false);
        var rows = new List<DataPathInfo>();
        foreach (var kind in Enum.GetValues<DataPathKind>())
        {
            var key = ZamanDataPaths.SettingKey(kind);
            var fallback = ZamanDataPaths.DefaultFor(kind);
            var current = stored.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : fallback;
            rows.Add(new DataPathInfo(
                kind,
                current,
                fallback,
                !string.Equals(current, fallback, StringComparison.OrdinalIgnoreCase),
                CountEntries(current)));
        }

        return rows;
    }

    public async Task<DataPathChangeResult> SetAsync(
        DataPathKind kind,
        string? newPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(newPath))
        {
            return DataPathChangeResult.EmptyPath;
        }

        var trimmed = newPath.Trim();
        if (!Path.IsPathFullyQualified(trimmed))
        {
            return DataPathChangeResult.NotAbsolute;
        }

        var target = Path.TrimEndingDirectorySeparator(Path.GetFullPath(trimmed));
        var defaultPath = Path.TrimEndingDirectorySeparator(ZamanDataPaths.DefaultFor(kind));
        var stored = await StoredAsync(cancellationToken).ConfigureAwait(false);
        var key = ZamanDataPaths.SettingKey(kind);
        var current = stored.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value) ? value : defaultPath;

        if (string.Equals(Path.TrimEndingDirectorySeparator(current), target, StringComparison.OrdinalIgnoreCase))
        {
            return DataPathChangeResult.SameAsCurrent;
        }

        if (Directory.Exists(target) && Directory.EnumerateFileSystemEntries(target).Any())
        {
            return DataPathChangeResult.TargetNotEmpty;
        }

        var moved = MoveContents(current, target);
        if (!moved)
        {
            return DataPathChangeResult.MoveFailed;
        }

        if (string.Equals(target, defaultPath, StringComparison.OrdinalIgnoreCase))
        {
            await RemoveSettingAsync(key, cancellationToken).ConfigureAwait(false);
            return DataPathChangeResult.Reset;
        }

        await WriteSettingAsync(key, target, cancellationToken).ConfigureAwait(false);
        return moved ? DataPathChangeResult.Moved : DataPathChangeResult.Changed;
    }

    public Task<DataPathChangeResult> ResetAsync(DataPathKind kind, CancellationToken cancellationToken = default)
        => SetAsync(kind, ZamanDataPaths.DefaultFor(kind), cancellationToken);

    /// <summary>
    /// Copies nothing and loses nothing: each entry is moved, and a name that already exists in the
    /// destination stops the whole move before anything is touched.
    /// </summary>
    private static bool MoveContents(string source, string destination)
    {
        try
        {
            Directory.CreateDirectory(destination);
            if (!Directory.Exists(source))
            {
                return true;
            }

            var entries = Directory.EnumerateFileSystemEntries(source).ToList();
            if (entries.Count == 0)
            {
                return true;
            }

            foreach (var entry in entries)
            {
                var name = Path.GetFileName(entry);
                if (Directory.Exists(Path.Combine(destination, name)) || File.Exists(Path.Combine(destination, name)))
                {
                    return false;
                }
            }

            foreach (var entry in entries)
            {
                var name = Path.GetFileName(entry);
                var to = Path.Combine(destination, name);
                if (Directory.Exists(entry))
                {
                    Directory.Move(entry, to);
                }
                else
                {
                    File.Move(entry, to);
                }
            }

            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static int CountEntries(string path)
    {
        try
        {
            return Directory.Exists(path) ? Directory.EnumerateFileSystemEntries(path).Count() : 0;
        }
        catch (IOException)
        {
            return 0;
        }
        catch (UnauthorizedAccessException)
        {
            return 0;
        }
    }

    private async Task<Dictionary<string, string>> StoredAsync(CancellationToken cancellationToken)
    {
        var keys = Enum.GetValues<DataPathKind>().Select(ZamanDataPaths.SettingKey).ToList();
        var rows = await _db.ApplicationSettings.AsNoTracking()
            .Where(x => keys.Contains(x.Key))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return rows.ToDictionary(x => x.Key, x => x.Value, StringComparer.OrdinalIgnoreCase);
    }

    private async Task WriteSettingAsync(string key, string value, CancellationToken cancellationToken)
    {
        var row = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, cancellationToken)
            .ConfigureAwait(false);
        if (row is null)
        {
            _db.ApplicationSettings.Add(new ApplicationSetting { Key = key, Value = value });
        }
        else
        {
            row.Value = value;
            row.UpdatedAt = DateTimeOffset.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    private async Task RemoveSettingAsync(string key, CancellationToken cancellationToken)
    {
        var row = await _db.ApplicationSettings.FirstOrDefaultAsync(x => x.Key == key, cancellationToken)
            .ConfigureAwait(false);
        if (row is not null)
        {
            _db.ApplicationSettings.Remove(row);
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
