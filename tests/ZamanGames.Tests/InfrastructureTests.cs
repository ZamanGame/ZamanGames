using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using ZamanGames.Database;
using ZamanGames.Diagnostics;
using ZamanGames.Infrastructure;

namespace ZamanGames.Tests;

public sealed class InfrastructureTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-inf-{Guid.NewGuid():N}");

    public InfrastructureTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private static ZamanDbContext ContextFor(string path) =>
        new(new DbContextOptionsBuilder<ZamanDbContext>().UseSqlite($"Data Source={path}").Options);

    [Fact]
    public void First_run_creates_the_database()
    {
        var dbPath = Path.Combine(_root, "data", "zamangames.db");
        var result = new DatabaseBootstrapper(ContextFor)
            .Bootstrap(dbPath, Path.Combine(_root, "backups"));

        Assert.True(result.Usable);
        Assert.Equal(DatabaseBootstrapOutcome.Created, result.Outcome);
        Assert.Null(result.BackupPath);
        Assert.True(File.Exists(dbPath));
    }

    [Fact]
    public void Second_run_backs_up_and_reports_current()
    {
        var dbPath = Path.Combine(_root, "zamangames.db");
        var backupDir = Path.Combine(_root, "backups");
        var bootstrapper = new DatabaseBootstrapper(ContextFor);

        Assert.True(bootstrapper.Bootstrap(dbPath, backupDir).Usable);
        var second = bootstrapper.Bootstrap(dbPath, backupDir);

        Assert.Equal(DatabaseBootstrapOutcome.AlreadyCurrent, second.Outcome);
        Assert.NotNull(second.BackupPath);
        Assert.True(File.Exists(second.BackupPath));
    }

    [Fact]
    public void Unusable_path_reports_a_typed_failure_without_throwing()
    {
        var dbPath = Path.Combine(_root, "not-a-file");
        Directory.CreateDirectory(dbPath);

        var result = new DatabaseBootstrapper(ContextFor).Bootstrap(dbPath, Path.Combine(_root, "backups"));

        Assert.False(result.Usable);
        Assert.Equal("DATABASE_BOOTSTRAP_FAILED", result.ErrorCode);
    }

    [Fact]
    public async Task Settings_round_trip_with_defaults()
    {
        var dbPath = Path.Combine(_root, "settings.db");
        new DatabaseBootstrapper(ContextFor).Bootstrap(dbPath, Path.Combine(_root, "backups"));

        await using var db = ContextFor(dbPath);
        var store = new SettingsStore(db);

        Assert.Equal("cyber-gaming", await store.GetThemeAsync());
        Assert.Equal(("ar", true), await store.GetLanguageAsync());
        Assert.Null(await store.GetAsync("missing.key"));

        await store.SetAsync("storage.games.root", @"D:\Games");
        await store.SetThemeAsync("retro-arcade");
        await store.SetLanguageAsync("en");

        Assert.Equal(@"D:\Games", await store.GetAsync("storage.games.root"));
        Assert.Equal("retro-arcade", await store.GetThemeAsync());
        Assert.Equal(("en", false), await store.GetLanguageAsync());
    }

    [Fact]
    public void File_logger_writes_structured_lines()
    {
        var logDir = Path.Combine(_root, "logs");
        using var provider = new ZamanFileLoggerProvider(logDir);
        var logger = provider.CreateLogger("ZamanGames.Tests");

        logger.LogInformation(new EventId(1001, "APP_START"), "app started, version {Version}", "0.1.0");
        logger.LogError(new InvalidOperationException("boom"), "launch failed code={Code}", "ENGINE_START_FAILED");

        var file = Directory.GetFiles(logDir, "zamangames-*.log").Single();
        var lines = File.ReadAllLines(file);

        Assert.Equal(2, lines.Length);
        Assert.Contains("level=information", lines[0]);
        Assert.Contains("category=ZamanGames.Tests", lines[0]);
        Assert.Contains("event=APP_START", lines[0]);
        Assert.Contains("level=error", lines[1]);
        Assert.Contains("exception=\"InvalidOperationException: boom\"", lines[1]);
    }
}
