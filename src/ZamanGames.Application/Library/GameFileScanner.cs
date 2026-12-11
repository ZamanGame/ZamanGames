using System.Security.Cryptography;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>Extensions the library can import, per console slug. Nothing here launches anything.</summary>
public static class SupportedFormats
{
    private static readonly Dictionary<string, string[]> ByConsole = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ps1"] = new[] { ".chd", ".cue", ".bin", ".pbp", ".iso" },
        ["ps2"] = new[] { ".chd", ".iso", ".bin" },
        ["ps3"] = new[] { ".iso", ".pkg", ".dec" },
        ["psp"] = new[] { ".iso", ".cso", ".chd" },
        ["nes"] = new[] { ".nes", ".fds", ".unf" },
        ["snes"] = new[] { ".sfc", ".smc" },
        ["n64"] = new[] { ".z64", ".n64", ".v64" },
        ["gb"] = new[] { ".gb" },
        ["gbc"] = new[] { ".gbc" },
        ["gba"] = new[] { ".gba" },
        ["nds"] = new[] { ".nds" },
        ["genesis"] = new[] { ".md", ".gen", ".bin" },
        ["dreamcast"] = new[] { ".chd", ".gdi", ".cdi" },
        ["arcade"] = new[] { ".zip", ".7z" },
    };

    public static IReadOnlyList<string> ForConsole(string consoleSlug) =>
        ByConsole.TryGetValue(consoleSlug, out var extensions) ? extensions : Array.Empty<string>();

    public static IReadOnlyCollection<string> AllExtensions =>
        ByConsole.Values.SelectMany(v => v).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

    /// <summary>Best guess of the console for a file, by extension. Ambiguous extensions return null.</summary>
    public static string? GuessConsole(string extension)
    {
        var matches = ByConsole
            .Where(pair => pair.Value.Contains(extension, StringComparer.OrdinalIgnoreCase))
            .Select(pair => pair.Key)
            .ToArray();

        return matches.Length == 1 ? matches[0] : null;
    }
}

public sealed record ScanProgress(int FilesSeen, int Candidates, string? CurrentFile);

public sealed record ScanResult(
    IReadOnlyList<ScannedGame> Games,
    IReadOnlyList<ScanProblem> Problems,
    int FilesSeen,
    bool Cancelled);

public sealed record ScanProblem(string Path, string Code, string Detail);

/// <summary>A game file found on disk, with everything the library needs to store it.</summary>
public sealed record ScannedGame(
    string FilePath,
    string Title,
    string FileFormat,
    long SizeBytes,
    string? ConsoleSlug,
    string Fingerprint);

/// <summary>
/// Scans folders for game files. Asynchronous, cancellable, reports progress, never throws on a
/// single unreadable file, and never deletes anything.
/// </summary>
public sealed class GameFileScanner
{
    private readonly IReadOnlyCollection<string> _extensions;

    public GameFileScanner(IReadOnlyCollection<string>? extensions = null) =>
        _extensions = extensions ?? SupportedFormats.AllExtensions;

    /// <param name="consoleSlug">
    /// Console the folders belong to. When a folder is assigned to a console (the normal case,
    /// because the same extension such as .iso or .chd belongs to several consoles), that value
    /// wins and the extension is only used to accept or reject the file. When it is null the
    /// console is guessed from the extension and stays null for ambiguous extensions.
    /// </param>
    public async Task<ScanResult> ScanAsync(
        IEnumerable<string> roots,
        IProgress<ScanProgress>? progress = null,
        CancellationToken cancellationToken = default,
        string? consoleSlug = null)
    {
        ArgumentNullException.ThrowIfNull(roots);

        var games = new List<ScannedGame>();
        var problems = new List<ScanProblem>();
        var seen = 0;
        var candidates = 0;

        foreach (var root in roots.Where(Directory.Exists))
        {
            foreach (var file in EnumerateFilesSafe(root, problems))
            {
                cancellationToken.ThrowIfCancellationRequested();
                seen++;

                var extension = Path.GetExtension(file);
                var accepted = consoleSlug is null
                    ? _extensions.Contains(extension, StringComparer.OrdinalIgnoreCase)
                    : SupportedFormats.ForConsole(consoleSlug).Contains(extension, StringComparer.OrdinalIgnoreCase);

                if (!accepted)
                {
                    continue;
                }

                candidates++;
                progress?.Report(new ScanProgress(seen, candidates, file));

                try
                {
                    var info = new FileInfo(file);
                    games.Add(new ScannedGame(
                        FilePath: info.FullName,
                        Title: Path.GetFileNameWithoutExtension(info.Name),
                        FileFormat: extension.TrimStart('.').ToLowerInvariant(),
                        SizeBytes: info.Length,
                        ConsoleSlug: consoleSlug ?? SupportedFormats.GuessConsole(extension),
                        Fingerprint: await FingerprintAsync(info, cancellationToken).ConfigureAwait(false)));
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    problems.Add(new ScanProblem(file, "FILE_UNREADABLE", ex.Message));
                }
            }
        }

        return new ScanResult(games, problems, seen, Cancelled: false);
    }

    private static IEnumerable<string> EnumerateFilesSafe(string root, List<ScanProblem> problems)
    {
        var stack = new Stack<string>();
        stack.Push(root);

        while (stack.Count > 0)
        {
            var directory = stack.Pop();

            string[] files;
            try
            {
                files = Directory.GetFiles(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                problems.Add(new ScanProblem(directory, "FOLDER_UNREADABLE", ex.Message));
                continue;
            }

            foreach (var file in files)
            {
                yield return file;
            }

            string[] subdirectories;
            try
            {
                subdirectories = Directory.GetDirectories(directory);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                problems.Add(new ScanProblem(directory, "FOLDER_UNREADABLE", ex.Message));
                continue;
            }

            foreach (var subdirectory in subdirectories)
            {
                stack.Push(subdirectory);
            }
        }
    }

    /// <summary>Size plus the first 1 MiB: cheap, and enough to spot the same file imported twice.</summary>
    private static async Task<string> FingerprintAsync(FileInfo info, CancellationToken cancellationToken)
    {
        await using var stream = info.OpenRead();
        var buffer = new byte[(int)Math.Min(info.Length, 1024 * 1024)];
        var read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
        using var sha = SHA256.Create();
        var hash = sha.ComputeHash(buffer.AsSpan(0, read).ToArray());
        return $"{info.Length:x}-{Convert.ToHexString(hash)[..16]}";
    }
}

/// <summary>Turns scan results into library rows, skipping files already in the library.</summary>
public sealed class GameLibraryImporter
{
    private readonly ZamanGames.Database.ZamanDbContext _db;

    public GameLibraryImporter(ZamanGames.Database.ZamanDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<ImportSummary> ImportAsync(
        ScanResult scan,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(scan);

        var existingPaths = _db.Games.Select(g => g.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        var duplicates = 0;
        var unsupported = 0;

        foreach (var candidate in scan.Games)
        {
            if (existingPaths.Contains(candidate.FilePath))
            {
                duplicates++;
                continue;
            }

            if (candidate.ConsoleSlug is null)
            {
                unsupported++;
                continue;
            }

            var console = _db.ConsoleSystems.FirstOrDefault(c => c.Slug == candidate.ConsoleSlug);
            if (console is null)
            {
                unsupported++;
                continue;
            }

            _db.Games.Add(new Game
            {
                Title = candidate.Title,
                ConsoleSystemId = console.Id,
                FilePath = candidate.FilePath,
                FileFormat = candidate.FileFormat,
                FileSizeBytes = candidate.SizeBytes,
                Status = GameStatus.Ok,
                AddedAt = DateTimeOffset.UtcNow,
            });
            existingPaths.Add(candidate.FilePath);
            added++;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return new ImportSummary(added, duplicates, unsupported);
    }
}

public sealed record ImportSummary(int Added, int Duplicates, int Unsupported);
