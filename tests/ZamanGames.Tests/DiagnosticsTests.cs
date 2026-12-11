using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Diagnostics;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

public sealed class DiagnosticsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-diag-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public DiagnosticsTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "diag.db");
    }

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    private async Task<ZamanDbContext> NewContextAsync()
    {
        var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);
        await db.Database.MigrateAsync();
        return db;
    }

    [Theory]
    [InlineData("mgba_libretro.dll", "mgba")]
    [InlineData("Mesen_Libretro.so", "Mesen")]
    [InlineData("beetle_psx_libretro.dylib", "beetle_psx")]
    public void A_core_file_name_gives_its_core_id(string fileName, string expected) =>
        Assert.Equal(expected, CoreDiscoveryService.CoreIdFromFileName(fileName));

    [Theory]
    [InlineData("SDL2.dll")]
    [InlineData("mgba.dll")]
    [InlineData("readme.txt")]
    public void A_file_that_is_not_a_libretro_core_has_no_core_id(string fileName) =>
        Assert.Null(CoreDiscoveryService.CoreIdFromFileName(fileName));

    [Fact]
    public async Task Discovery_names_known_cores_hashes_them_and_lists_the_rest()
    {
        var cores = Path.Combine(_root, "cores");
        Directory.CreateDirectory(cores);
        await File.WriteAllBytesAsync(Path.Combine(cores, "mgba_libretro.dll"), new byte[128]);
        await File.WriteAllBytesAsync(Path.Combine(cores, "mystery_core_libretro.dll"), new byte[64]);
        await File.WriteAllBytesAsync(Path.Combine(cores, "SDL2.dll"), new byte[32]);

        var report = await new CoreDiscoveryService().DiscoverAsync(cores);

        Assert.True(report.RootExists);
        Assert.Equal(2, report.Cores.Count);
        Assert.Equal(1, report.KnownCount);
        Assert.Contains(report.Cores, c => c.CoreId == "mgba" && c.IsKnown && c.SystemSlugs.Contains("gba"));
        Assert.Contains(report.Cores, c => c.CoreId == "mystery_core" && !c.IsKnown && c.SystemSlugs.Count == 0);
        Assert.Single(report.UnknownFiles);
        Assert.All(report.Cores, c => Assert.Equal(64, c.Sha256.Length));
    }

    [Fact]
    public async Task A_missing_cores_folder_is_reported_not_thrown()
    {
        var report = await new CoreDiscoveryService().DiscoverAsync(Path.Combine(_root, "nope"));
        Assert.False(report.RootExists);
        Assert.Empty(report.Cores);
    }

    [Fact]
    public async Task A_healthy_install_reports_no_failure()
    {
        using var db = await NewContextAsync();
        var games = Path.Combine(_root, "games");
        Directory.CreateDirectory(games);
        db.StorageLocations.Add(new StorageLocation { Kind = StorageKind.Games, Path = games, IsPrimary = true });
        await db.SaveChangesAsync();

        var cores = Path.Combine(_root, "cores");
        Directory.CreateDirectory(cores);
        await File.WriteAllBytesAsync(Path.Combine(cores, "mgba_libretro.dll"), new byte[16]);

        var report = await new DiagnosticsService(db, _root).RunAsync(cores);

        Assert.False(report.HasFailure);
        Assert.Equal(1, report.CoresFound);
        Assert.Contains(report.Checks, c => c.Id == "diag.dataRootWritable" && c.Severity == CheckSeverity.Ok);
        Assert.Contains(report.Checks, c => c.Id == "diag.databaseOk");
        Assert.Contains(report.Checks, c => c.Id == "diag.roots" && c.Detail == "1");
        Assert.DoesNotContain(report.Checks, c => c.Id == "diag.rootsMissing");
    }

    [Fact]
    public async Task An_unplugged_root_and_no_cores_are_warnings_with_their_paths()
    {
        using var db = await NewContextAsync();
        var gone = Path.Combine(_root, "usb");
        db.StorageLocations.Add(new StorageLocation { Kind = StorageKind.Games, Path = gone, IsPrimary = true });
        await db.SaveChangesAsync();

        var report = await new DiagnosticsService(db, _root).RunAsync(Path.Combine(_root, "no-cores"));

        Assert.False(report.HasFailure);
        Assert.Contains(report.Checks, c => c.Id == "diag.rootsMissing" && c.Detail.Contains(gone));
        Assert.Contains(report.Checks, c => c.Id == "diag.coresFolderMissing" && c.Severity == CheckSeverity.Warning);
        Assert.Contains(report.Checks, c => c.Id == "diag.coresNone");
    }

    [Fact]
    public async Task A_missing_data_folder_is_a_failure()
    {
        using var db = await NewContextAsync();
        var report = await new DiagnosticsService(db, Path.Combine(_root, "absent")).RunAsync(Path.Combine(_root, "no-cores"));
        Assert.True(report.HasFailure);
        Assert.Contains(report.Checks, c => c.Id == "diag.dataRootMissing" && c.Severity == CheckSeverity.Failed);
    }

    [Fact]
    public async Task Missing_games_are_counted_in_the_library_check()
    {
        using var db = await NewContextAsync();
        var console = new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();
        db.Games.Add(new Game
        {
            Title = "Gone",
            ConsoleSystemId = console.Id,
            FilePath = Path.Combine(_root, "gone.gba"),
            FileFormat = "gba",
            FileSizeBytes = 1,
            Status = GameStatus.MissingFile,
        });
        await db.SaveChangesAsync();

        var report = await new DiagnosticsService(db, _root).RunAsync(Path.Combine(_root, "no-cores"));

        Assert.Contains(report.Checks, c => c.Id == "diag.libraryMissing" && c.Detail == "1");
    }
}
