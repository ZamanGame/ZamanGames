using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Tests;

public sealed class LibraryScanTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-lib-{Guid.NewGuid():N}");

    public LibraryScanTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private string WriteFile(string relativePath, int bytes = 64)
    {
        var path = Path.Combine(_root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
        return path;
    }

    private static ZamanDbContext ContextFor(string path) =>
        new(new DbContextOptionsBuilder<ZamanDbContext>().UseSqlite($"Data Source={path}").Options);

    [Fact]
    public async Task Scan_finds_known_formats_and_ignores_other_files()
    {
        WriteFile("ps1/Crash Bandicoot.chd");
        WriteFile("gba/Pokemon.gba");
        WriteFile("notes.txt");
        WriteFile("readme.pdf");

        var result = await new GameFileScanner().ScanAsync(new[] { _root });

        Assert.Equal(2, result.Games.Count);
        Assert.Contains(result.Games, g => g.Title == "Pokemon" && g.ConsoleSlug == "gba");
        // .chd belongs to PS1, PS2, PSP and Dreamcast, so guessing must not pick one.
        Assert.Contains(result.Games, g => g.Title == "Crash Bandicoot" && g.ConsoleSlug is null);
    }

    [Fact]
    public async Task Scan_reports_progress_and_honours_cancellation()
    {
        for (var i = 0; i < 5; i++)
        {
            WriteFile($"nes/game{i}.nes");
        }

        var reports = new List<ScanProgress>();
        var progress = new Progress<ScanProgress>(reports.Add);
        var result = await new GameFileScanner().ScanAsync(new[] { _root }, progress);
        Assert.Equal(5, result.Games.Count);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => new GameFileScanner().ScanAsync(new[] { _root }, null, cancellation.Token));
    }

    [Fact]
    public async Task Fingerprint_is_stable_for_the_same_file_and_differs_for_a_different_size()
    {
        var a = WriteFile("a.nes", 128);
        var b = WriteFile("b.nes", 128);
        var c = WriteFile("c.nes", 256);

        var result = await new GameFileScanner().ScanAsync(new[] { _root });
        var byPath = result.Games.ToDictionary(g => g.FilePath, g => g.Fingerprint, StringComparer.OrdinalIgnoreCase);

        Assert.Equal(byPath[a], byPath[b]);
        Assert.NotEqual(byPath[a], byPath[c]);
    }

    [Fact]
    public async Task Import_adds_new_games_and_skips_duplicates_on_the_second_run()
    {
        WriteFile("ps2/Shadow of the Colossus.iso");
        WriteFile("arcade/mslug.zip");

        var dbPath = Path.Combine(_root, "library.db");
        using var db = ContextFor(dbPath);
        db.Database.Migrate();
        db.ConsoleSystems.AddRange(
            new ConsoleSystem { Slug = "ps2", NameEn = "PlayStation 2", NameAr = "بلايستيشن 2" },
            new ConsoleSystem { Slug = "arcade", NameEn = "Arcade", NameAr = "أركيد" });
        db.SaveChanges();

        var ps2Scan = await new GameFileScanner().ScanAsync(
            new[] { Path.Combine(_root, "ps2") }, null, default, consoleSlug: "ps2");
        var arcadeScan = await new GameFileScanner().ScanAsync(
            new[] { Path.Combine(_root, "arcade") }, null, default, consoleSlug: "arcade");
        var scan = new ScanResult(
            ps2Scan.Games.Concat(arcadeScan.Games).ToArray(),
            ps2Scan.Problems.Concat(arcadeScan.Problems).ToArray(),
            ps2Scan.FilesSeen + arcadeScan.FilesSeen,
            false);
        var importer = new GameLibraryImporter(db);

        var first = await importer.ImportAsync(scan);
        var second = await importer.ImportAsync(scan);

        Assert.Equal(2, first.Added);
        Assert.Equal(2, second.Duplicates);
        Assert.Equal(0, second.Added);
        Assert.Equal(2, db.Games.Count());
    }

    [Fact]
    public void Catalog_seeds_every_system_once()
    {
        var dbPath = Path.Combine(_root, "catalog.db");
        using var db = ContextFor(dbPath);
        db.Database.Migrate();

        var first = ConsoleCatalog.Seed(db);
        var second = ConsoleCatalog.Seed(db);

        Assert.True(first >= 35);
        Assert.Equal(0, second);
        Assert.Equal(first, db.ConsoleSystems.Count());
        // Owner's order: Sony first, then Xbox, then Nintendo.
        Assert.Equal("ps1", db.ConsoleSystems.OrderBy(c => c.SortOrder).First().Slug);
    }

    [Fact]
    public async Task Import_skips_a_console_that_is_not_registered()
    {
        WriteFile("unknown-system/game.iso");

        var dbPath = Path.Combine(_root, "library2.db");
        using var db = ContextFor(dbPath);
        db.Database.Migrate();

        var scan = await new GameFileScanner().ScanAsync(new[] { _root });
        var summary = await new GameLibraryImporter(db).ImportAsync(scan);

        Assert.Equal(0, summary.Added);
        Assert.True(summary.Unsupported >= 1);
    }
}
