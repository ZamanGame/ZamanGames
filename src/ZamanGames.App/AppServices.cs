using System.IO;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZamanGames.Application.Library;
using ZamanGames.Core.Contracts;
using ZamanGames.Core.Runtime;
using ZamanGames.Database;
using ZamanGames.Diagnostics;
using ZamanGames.Emulation.Adapters.Development;
using ZamanGames.Infrastructure;

namespace ZamanGames.App;

/// <summary>Application composition root. Nothing here talks to an engine directly.</summary>
public sealed class AppServices : IDisposable
{
    private readonly ServiceProvider _provider;

    public AppServices()
    {
        var dataRoot = AppPaths.DataRoot;
        Directory.CreateDirectory(dataRoot);

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddZamanFile(ZamanLogging.DefaultLogDirectory(dataRoot));
        });

        services.AddDbContext<ZamanDbContext>(options =>
            options.UseSqlite($"Data Source={AppPaths.DatabasePath}"));

        services.AddSingleton<SettingsStore>();
        services.AddSingleton<GameFileScanner>();
        services.AddScoped<GameLibraryImporter>();
        services.AddSingleton<ICoreRegistry>(_ =>
        {
            var registry = new CoreRegistry();
            // The development adapter is a test component: it loads no game and draws nothing. It
            // used to be registered unconditionally, so every build - including one a person
            // installs - told them the machine had "Test Adapter (development only)" as its core.
            // It is registered only when a test or a diagnostic asks for it by name.
            if (string.Equals(
                    Environment.GetEnvironmentVariable("ZAMAN_TEST_ADAPTER"),
                    "1",
                    StringComparison.Ordinal))
            {
                registry.Register(new TestCoreAdapter("test-system"));
            }

            return registry;
        });

        _provider = services.BuildServiceProvider();
        Logger = _provider.GetRequiredService<ILoggerFactory>().CreateLogger("ZamanGames.App");
    }

    public ILogger Logger { get; }

    /// <summary>Result of the one bootstrap run performed at startup.</summary>
    public DatabaseBootstrapResult? BootstrapResult { get; private set; }

    /// <summary>
    /// How many cores are actually on this machine. It is counted once at startup, off the UI
    /// thread, because the window reads it while drawing: awaiting a scan there deadlocked the
    /// window twice, and a number this small does not need a scan per repaint.
    /// </summary>
    public int InstalledCoreCount { get; private set; }

    /// <summary>
    /// The games the home screen shows, read here once at startup. The window only binds this list:
    /// a query on the drawing path is what broke the core-manager picture, and there is no reason
    /// to ask a local database the same question every time a window is painted.
    /// </summary>
    /// <summary>Why the recent-games read came back empty, in the app's own words. Empty when it worked.</summary>
    public static string RecentGamesError { get; private set; } = "";

    public IReadOnlyList<ZamanGames.App.Views.GameCard> RecentGames { get; private set; }
        = Array.Empty<ZamanGames.App.Views.GameCard>();

    public DatabaseBootstrapResult Bootstrap()
    {
        // Counted here, before any window exists, on a thread of its own: the UI thread never waits
        // on this, so it cannot deadlock the way the screenshot path did.
        try
        {
            InstalledCoreCount = System.Threading.Tasks.Task
                .Run(() => new ZamanGames.Application.Diagnostics.CoreDiscoveryService()
                    .DiscoverAsync(AppPaths.CoresRoot).GetAwaiter().GetResult())
                .GetAwaiter().GetResult()
                .Cores.Count;
            Logger.LogInformation(
                new EventId(1108, "CORES"),
                "cores on this machine: {Count} in {Folder}",
                InstalledCoreCount,
                AppPaths.CoresRoot);
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or UnauthorizedAccessException)
        {
            InstalledCoreCount = 0;
            Logger.LogWarning(new EventId(1109, "CORES_FAILED"), "counting the cores failed: {Message}", ex.Message);
        }

        // Firmware first: a core that needs it must find it before any game is started, and the
        // answer is logged either way so a machine without it is never a mystery.
        var firmware = ZamanGames.Application.Emulation.FirmwareService.Install(
            AppPaths.SystemRoot,
            AppPaths.BundledFirmwarePath);
        Logger.LogInformation(
            new EventId(1107, "FIRMWARE"),
            "playstation firmware: {Detail} path={Path} bytes={Bytes}",
            firmware.Detail,
            firmware.Path,
            firmware.Bytes);

        // The core host runs as a second process of this same binary; it inherits this, so a core
        // started out of process reads the same system directory the window does.
        Environment.SetEnvironmentVariable("ZAMAN_SYSTEM_DIR", AppPaths.SystemRoot);

        var bootstrapper = new DatabaseBootstrapper(path =>
            new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
                .UseSqlite($"Data Source={path}")
                .Options));

        var result = bootstrapper.Bootstrap(AppPaths.DatabasePath, AppPaths.BackupRoot);
        BootstrapResult = result;

        // Read once, here, before any window exists. A home-screen nicety must never be able to stop
        // the program from starting, so anything at all that goes wrong here leaves an empty row.
        if (result.Usable)
        try
        {
            using var scope = _provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<ZamanDbContext>();
            // SQLite refuses ORDER BY on a DateTimeOffset, so the ordering happens on this side of the
            // query. Only the fields the row draws are read, so a big library is still cheap here.
            RecentGames = db.Games
                .Select(g => new
                {
                    g.Id,
                    g.Title,
                    g.FilePath,
                    g.LastPlayedAt,
                    ConsoleName = g.ConsoleSystem!.NameAr ?? g.ConsoleSystem!.NameEn,
                    CoverPath = g.Artwork
                        .Where(a => a.Kind == ZamanGames.Domain.Enums.ArtworkKind.Cover)
                        .Select(a => a.Path)
                        .FirstOrDefault(),
                })
                .AsEnumerable()
                .OrderByDescending(g => g.LastPlayedAt ?? DateTimeOffset.MinValue)
                .ThenBy(g => g.Title)
                .Take(8)
                .Select(g => new ZamanGames.App.Views.GameCard(g.Id, g.Title, g.ConsoleName ?? string.Empty, FilePath: g.FilePath, CoverPath: g.CoverPath))
                .ToList();
        }
        catch (Exception ex)
        {
            RecentGames = Array.Empty<ZamanGames.App.Views.GameCard>();
            RecentGamesError = ex.GetType().Name + ": " + ex.Message;
            Logger.LogWarning(new EventId(1110, "RECENT_FAILED"), "reading the recent games failed: {Message}", ex.Message);
        }
        if (result.Usable)
        {
            Logger.LogInformation(new EventId(1001, "DATABASE_READY"), "database {Outcome} at {Path}", result.Outcome, AppPaths.DatabasePath);
            using var scope = _provider.CreateScope();
            var seeded = ConsoleCatalog.Seed(scope.ServiceProvider.GetRequiredService<ZamanDbContext>());
            if (seeded > 0)
            {
                Logger.LogInformation(new EventId(1005, "CONSOLE_CATALOG_SEEDED"), "seeded {Count} console systems", seeded);
            }

            // The stored folder choices are applied before anything else reads a path, so the core
            // manager, the firmware installer and the backups all agree on where the data lives.
            var pathService = new ZamanGames.Application.Storage.DataPathService(
                scope.ServiceProvider.GetRequiredService<ZamanDbContext>());
            var pathRows = pathService.ListAsync().GetAwaiter().GetResult();
            AppPaths.ApplyOverrides(pathRows
                .Where(row => row.IsOverridden)
                .Select(row => new KeyValuePair<ZamanGames.Application.Storage.DataPathKind, string>(row.Kind, row.CurrentPath)));
            // The core host reads this variable, so it is set again now that the stored choice is known.
            Environment.SetEnvironmentVariable("ZAMAN_SYSTEM_DIR", AppPaths.SystemRoot);

            // Cores that ship beside the executable are placed in the cores folder the app reads, so a
            // portable copy plays something on its first run instead of opening an empty library.
            var bundled = ZamanGames.Application.Emulation.CoreBundleInstaller.Install(
                Path.Combine(AppContext.BaseDirectory, "cores"),
                AppPaths.CoresRoot);
            if (bundled.Copied > 0 || bundled.AlreadyPresent > 0 || bundled.Skipped > 0)
            {
                Logger.LogInformation(
                    new EventId(1109, "CORE_BUNDLE"),
                    "bundled cores: copied={Copied} present={Present} skipped={Skipped} into {Path}",
                    bundled.Copied,
                    bundled.AlreadyPresent,
                    bundled.Skipped,
                    AppPaths.CoresRoot);
            }
            Logger.LogInformation(
                new EventId(1108, "DATA_PATHS"),
                "data paths: {Detail}",
                string.Join(", ", pathRows.Select(row => $"{row.Kind}={row.CurrentPath} entries={row.EntryCount}")));

            // A session that was never closed is what a killed app leaves behind: close it now, so
            // the history shows a bounded play instead of one that looks like it is still running.
            var closed = new PlayHistoryService(scope.ServiceProvider.GetRequiredService<ZamanDbContext>())
                .CloseOpenSessionsAsync(DateTimeOffset.UtcNow, "closed when the app started again")
                .GetAwaiter()
                .GetResult();
            if (closed > 0)
            {
                Logger.LogInformation(new EventId(1006, "PLAY_SESSIONS_CLOSED"), "closed {Count} play sessions left open", closed);
            }
        }
        else
        {
            Logger.LogError(new EventId(1002, "DATABASE_FAILED"), "database bootstrap failed: {Code} {Detail}", result.ErrorCode, result.Detail);
        }

        return result;
    }

    public T GetRequiredService<T>() where T : notnull => _provider.GetRequiredService<T>();

    public void Dispose() => _provider.Dispose();
}

/// <summary>
/// User data lives outside Program Files so the app works without elevation and an
/// uninstall can never take the library with it.
/// </summary>
public static class AppPaths
{
    private static readonly Dictionary<ZamanGames.Application.Storage.DataPathKind, string> Overrides = new();

    public static string DataRoot => ZamanGames.Application.Storage.ZamanDataPaths.DataRoot;

    public static string DatabasePath => Path.Combine(DataRoot, "data", "zamangames.db");

    /// <summary>
    /// Where the folders actually are. Called once at startup from the stored settings, so every
    /// consumer of CoresRoot/SystemRoot/BackupRoot sees the folder the user chose - a path setting
    /// that nothing read would be a control that lies.
    /// </summary>
    public static void ApplyOverrides(IEnumerable<KeyValuePair<ZamanGames.Application.Storage.DataPathKind, string>> overrides)
    {
        Overrides.Clear();
        foreach (var pair in overrides)
        {
            if (!string.IsNullOrWhiteSpace(pair.Value) && Path.IsPathFullyQualified(pair.Value))
            {
                Overrides[pair.Key] = Path.TrimEndingDirectorySeparator(pair.Value);
            }
        }
    }

    private static string Resolve(ZamanGames.Application.Storage.DataPathKind kind)
        => Overrides.TryGetValue(kind, out var path) && !string.IsNullOrWhiteSpace(path)
            ? path
            : ZamanGames.Application.Storage.ZamanDataPaths.DefaultFor(kind);

    public static string BackupRoot => Resolve(ZamanGames.Application.Storage.DataPathKind.Backups);

    /// <summary>Where the cores themselves live: one file per core, named as libretro names them.</summary>
    public static string CoresRoot => Resolve(ZamanGames.Application.Storage.DataPathKind.Cores);

    /// <summary>
    /// The directory a core reads its system files from: firmware, and anything else a core expects
    /// to find beside it. The PlayStation firmware is placed here by the app, never by the user.
    /// </summary>
    public static string SystemRoot => Resolve(ZamanGames.Application.Storage.DataPathKind.System);

    /// <summary>Where the workflow puts the OpenBIOS image it built, next to the executable.</summary>
    public static string BundledFirmwarePath => Path.Combine(AppContext.BaseDirectory, "firmware", "openbios.bin");
}
