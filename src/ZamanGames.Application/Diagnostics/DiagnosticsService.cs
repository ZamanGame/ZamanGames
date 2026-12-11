using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;
using ZamanGames.Database;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Diagnostics;

public enum CheckSeverity
{
    Ok = 0,
    Warning = 1,
    Failed = 2,
}

/// <summary>
/// One diagnostic result. The id is stable so the UI can localize it; the detail is a neutral
/// value (a path or a number), never a sentence that would need translating twice.
/// </summary>
public sealed record DiagnosticCheck(string Id, CheckSeverity Severity, string Detail);

/// <summary>Everything the diagnostics screen shows in one pass.</summary>
public sealed record DiagnosticsReport(
    IReadOnlyList<DiagnosticCheck> Checks,
    int CoresFound,
    int CoresKnown,
    int UnknownFiles,
    int CoresVerified)
{
    public bool HasFailure => Checks.Any(c => c.Severity == CheckSeverity.Failed);
}

/// <summary>
/// Answers the question "can this install work?" before any engine does: is the data folder
/// usable, does the database open, are the storage roots reachable, is there a cores folder and
/// what is in it, is there room on the disk, and does the library have files it cannot find.
/// Every check reports a severity instead of throwing, so a broken install still shows a screen.
/// </summary>
public sealed class DiagnosticsService
{
    private const long LowDiskThresholdBytes = 2L * 1024 * 1024 * 1024;

    private readonly ZamanDbContext _db;
    private readonly string _dataRoot;
    private readonly CoreDiscoveryService _discovery;
    private readonly LibretroCoreProbe _probe;
    private readonly IAudioSinkFactory? _audioFactory;
    private readonly RetroPadKeyMap _keyMap;

    public DiagnosticsService(
        ZamanDbContext db,
        string dataRoot,
        CoreDiscoveryService? discovery = null,
        LibretroCoreProbe? probe = null,
        IAudioSinkFactory? audioFactory = null,
        RetroPadKeyMap? keyMap = null)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _dataRoot = dataRoot ?? string.Empty;
        _discovery = discovery ?? new CoreDiscoveryService();
        _probe = probe ?? new LibretroCoreProbe();
        _audioFactory = audioFactory;
        _keyMap = keyMap ?? RetroPadKeyMap.CreateDefault();
    }

    public async Task<DiagnosticsReport> RunAsync(
        string coresPath,
        CancellationToken cancellationToken = default)
    {
        var checks = new List<DiagnosticCheck>();

        checks.Add(CheckDataRoot());
        checks.Add(await CheckDatabaseAsync(cancellationToken).ConfigureAwait(false));
        checks.AddRange(await CheckStorageRootsAsync(cancellationToken).ConfigureAwait(false));

        var discovery = await _discovery.DiscoverAsync(coresPath, cancellationToken).ConfigureAwait(false);
        checks.Add(new DiagnosticCheck(
            discovery.RootExists ? "diag.coresFolder" : "diag.coresFolderMissing",
            discovery.RootExists ? CheckSeverity.Ok : CheckSeverity.Warning,
            string.IsNullOrWhiteSpace(discovery.RootPath) ? "-" : discovery.RootPath));

        checks.Add(new DiagnosticCheck(
            discovery.Cores.Count > 0 ? "diag.coresFound" : "diag.coresNone",
            discovery.Cores.Count > 0 ? CheckSeverity.Ok : CheckSeverity.Warning,
            discovery.Cores.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // A discovered core is only "verified" when it answers the libretro API call. Loading a
        // core runs the code in that file, so this happens only when the user asks for diagnostics.
        var verified = 0;
        var failed = new List<string>();
        foreach (var core in discovery.Cores)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = _probe.Probe(core.Path);
            if (result.IsVerified)
            {
                verified++;
            }
            else
            {
                // One line per file: a file name and a reason, never a ratio glued to a Latin
                // string, because a ratio like 0/1 reverses inside an Arabic sentence.
                failed.Add($"{core.FileName} - {result.Status}");
            }
        }

        if (discovery.Cores.Count > 0)
        {
            checks.Add(new DiagnosticCheck(
                "diag.coresVerified",
                failed.Count == 0 ? CheckSeverity.Ok : CheckSeverity.Warning,
                verified.ToString(System.Globalization.CultureInfo.InvariantCulture)));

            foreach (var failure in failed)
            {
                checks.Add(new DiagnosticCheck("diag.coreUnverified", CheckSeverity.Warning, failure));
            }
        }

        if (discovery.UnknownFiles.Count > 0)
        {
            checks.Add(new DiagnosticCheck(
                "diag.unknownFiles",
                CheckSeverity.Warning,
                string.Join(", ", discovery.UnknownFiles)));
        }

        // Input is reported as a count of bound keys: it is a fact about the mapping, not a claim
        // that a pad works, which only a real game can show.
        checks.Add(new DiagnosticCheck(
            "diag.inputMap",
            _keyMap.Count > 0 ? CheckSeverity.Ok : CheckSeverity.Warning,
            _keyMap.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        // The sound device is opened once and closed again. That proves the device accepts the
        // format; it does not prove anyone hears anything, so a refusal is a warning, not a pass.
        var audio = AudioDeviceProbe.Probe(_audioFactory);
        if (!audio.Probed)
        {
            checks.Add(new DiagnosticCheck("diag.audioNotProbed", CheckSeverity.Warning, "-"));
        }
        else if (audio.Opened)
        {
            checks.Add(new DiagnosticCheck(
                "diag.audioOk",
                CheckSeverity.Ok,
                string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0} Hz", audio.SampleRate)));
        }
        else
        {
            checks.Add(new DiagnosticCheck("diag.audioUnavailable", CheckSeverity.Warning, audio.Error ?? "-"));
        }

        checks.Add(CheckDiskSpace());
        checks.Add(await CheckLibraryAsync(cancellationToken).ConfigureAwait(false));

        return new DiagnosticsReport(checks, discovery.Cores.Count, discovery.KnownCount, discovery.UnknownFiles.Count, verified);
    }

    private DiagnosticCheck CheckDataRoot()
    {
        if (string.IsNullOrWhiteSpace(_dataRoot) || !Directory.Exists(_dataRoot))
        {
            return new DiagnosticCheck("diag.dataRootMissing", CheckSeverity.Failed, _dataRoot);
        }

        try
        {
            var probe = Path.Combine(_dataRoot, $".diag-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);
            return new DiagnosticCheck("diag.dataRootWritable", CheckSeverity.Ok, _dataRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new DiagnosticCheck("diag.dataRootReadOnly", CheckSeverity.Failed, _dataRoot);
        }
    }

    private async Task<DiagnosticCheck> CheckDatabaseAsync(CancellationToken cancellationToken)
    {
        try
        {
            var games = await _db.Games.CountAsync(cancellationToken).ConfigureAwait(false);
            return new DiagnosticCheck("diag.databaseOk", CheckSeverity.Ok, games.ToString(System.Globalization.CultureInfo.InvariantCulture));
        }
        catch (Exception ex) when (ex is InvalidOperationException or Microsoft.Data.Sqlite.SqliteException)
        {
            return new DiagnosticCheck("diag.databaseFailed", CheckSeverity.Failed, ex.GetType().Name);
        }
    }

    private async Task<IReadOnlyList<DiagnosticCheck>> CheckStorageRootsAsync(CancellationToken cancellationToken)
    {
        var roots = await _db.StorageLocations
            .Where(s => s.Kind == StorageKind.Games)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        if (roots.Count == 0)
        {
            return new[] { new DiagnosticCheck("diag.noRoots", CheckSeverity.Warning, "0") };
        }

        var missing = roots.Where(r => !Directory.Exists(r.Path)).Select(r => r.Path).ToList();
        var checks = new List<DiagnosticCheck>
        {
            new("diag.roots", CheckSeverity.Ok, roots.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)),
        };

        if (missing.Count > 0)
        {
            checks.Add(new DiagnosticCheck("diag.rootsMissing", CheckSeverity.Warning, string.Join(", ", missing)));
        }

        return checks;
    }

    private DiagnosticCheck CheckDiskSpace()
    {
        try
        {
            var path = string.IsNullOrWhiteSpace(_dataRoot) ? Path.GetTempPath() : _dataRoot;
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            if (string.IsNullOrEmpty(root))
            {
                return new DiagnosticCheck("diag.diskUnknown", CheckSeverity.Warning, "-");
            }

            var free = new DriveInfo(root).AvailableFreeSpace;
            var gigabytes = (free / (1024d * 1024 * 1024)).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
            return new DiagnosticCheck(
                free < LowDiskThresholdBytes ? "diag.diskLow" : "diag.diskFree",
                free < LowDiskThresholdBytes ? CheckSeverity.Warning : CheckSeverity.Ok,
                gigabytes);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return new DiagnosticCheck("diag.diskUnknown", CheckSeverity.Warning, "-");
        }
    }

    private async Task<DiagnosticCheck> CheckLibraryAsync(CancellationToken cancellationToken)
    {
        var missing = await _db.Games
            .CountAsync(g => g.Status == GameStatus.MissingFile, cancellationToken)
            .ConfigureAwait(false);

        return new DiagnosticCheck(
            missing > 0 ? "diag.libraryMissing" : "diag.libraryOk",
            missing > 0 ? CheckSeverity.Warning : CheckSeverity.Ok,
            missing.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }
}
