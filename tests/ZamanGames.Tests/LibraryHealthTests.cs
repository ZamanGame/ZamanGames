using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

public sealed class LibraryHealthTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-health-{Guid.NewGuid():N}");

    public LibraryHealthTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    private static ZamanDbContext ContextFor(string path) =>
        new(new DbContextOptionsBuilder<ZamanDbContext>().UseSqlite($"Data Source={path}").Options);

    private async Task<(ZamanDbContext Db, Game Game, string FilePath)> SetupAsync()
    {
        var gameFile = Path.Combine(_root, "game.gba");
        await File.WriteAllBytesAsync(gameFile, new byte[32]);

        var db = ContextFor(Path.Combine(_root, "health.db"));
        await db.Database.MigrateAsync();
        var console = new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var game = new Game
        {
            Title = "Test",
            ConsoleSystemId = console.Id,
            FilePath = gameFile,
            FileFormat = "gba",
            FileSizeBytes = 32,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();

        return (db, game, gameFile);
    }

    [Fact]
    public async Task Missing_file_sets_the_status_and_keeps_the_row()
    {
        var (db, game, gameFile) = await SetupAsync();
        var service = new LibraryHealthService(db);

        var healthy = await service.CheckAsync();
        Assert.Equal(0, healthy.Missing);

        File.Delete(gameFile);
        var afterDelete = await service.CheckAsync();

        Assert.Equal(1, afterDelete.Missing);
        Assert.Contains(game.Id, afterDelete.MissingGameIds);
        Assert.Equal(GameStatus.MissingFile, db.Games.Single().Status);
        Assert.Equal(1, db.Games.Count());
    }

    [Fact]
    public async Task Relocate_restores_a_missing_game_to_a_new_path()
    {
        var (db, game, gameFile) = await SetupAsync();
        var service = new LibraryHealthService(db);
        File.Delete(gameFile);
        await service.CheckAsync();

        var moved = Path.Combine(_root, "moved", "game.gba");
        Directory.CreateDirectory(Path.GetDirectoryName(moved)!);
        await File.WriteAllBytesAsync(moved, new byte[64]);

        var relocated = await service.RelocateAsync(game.Id, moved);

        Assert.True(relocated);
        var stored = db.Games.Single();
        Assert.Equal(GameStatus.Ok, stored.Status);
        Assert.Equal(64, stored.FileSizeBytes);
        Assert.Equal(Path.GetFullPath(moved), stored.FilePath);
    }

    [Fact]
    public async Task Relocate_refuses_a_path_that_does_not_exist()
    {
        var (db, game, _) = await SetupAsync();
        var service = new LibraryHealthService(db);

        var relocated = await service.RelocateAsync(game.Id, Path.Combine(_root, "nope.gba"));

        Assert.False(relocated);
        Assert.Equal(GameStatus.Ok, db.Games.Single().Status);
    }

    [Fact]
    public void Ordering_sorts_by_title_and_console()
    {
        var games = new[]
        {
            new ScannedGame("/b.iso", "Zelda", "iso", 1, "n64", "x"),
            new ScannedGame("/a.iso", "Alpha", "iso", 1, "ps1", "y"),
            new ScannedGame("/c.iso", "Mario", "iso", 1, "n64", "z"),
        };

        Assert.Equal(new[] { "Alpha", "Mario", "Zelda" },
            LibraryOrdering.Apply(games, LibrarySort.TitleAscending).Select(g => g.Title));
        Assert.Equal(new[] { "Zelda", "Mario", "Alpha" },
            LibraryOrdering.Apply(games, LibrarySort.TitleDescending).Select(g => g.Title));
        // Grouped by console slug (n64 before ps1), then by title inside each console.
        Assert.Equal(new[] { "Mario", "Zelda", "Alpha" },
            LibraryOrdering.Apply(games, LibrarySort.Console).Select(g => g.Title));
    }

    [Fact]
    public async Task A_moved_file_is_found_in_another_tracked_root()
    {
        var (db, game, _) = await SetupAsync();
        var otherRoot = Path.Combine(_root, "usb");
        Directory.CreateDirectory(otherRoot);
        var moved = Path.Combine(otherRoot, Path.GetFileName(game.FilePath));
        await File.WriteAllBytesAsync(moved, new byte[32]);

        db.StorageLocations.Add(new StorageLocation { Kind = StorageKind.Games, Path = otherRoot, IsPrimary = true });
        await db.SaveChangesAsync();

        var health = new LibraryHealthService(db);
        var candidates = await health.FindInOtherRootsAsync(game.Id);

        Assert.Single(candidates);
        Assert.Equal(moved, candidates[0]);
        Assert.True(await health.RelocateAsync(game.Id, candidates[0]));
        Assert.Equal(GameStatus.Ok, (await db.Games.FindAsync(game.Id))!.Status);
    }

    [Fact]
    public async Task A_same_named_file_of_a_different_size_is_not_offered()
    {
        var (db, game, _) = await SetupAsync();
        var otherRoot = Path.Combine(_root, "usb2");
        Directory.CreateDirectory(otherRoot);
        await File.WriteAllBytesAsync(Path.Combine(otherRoot, Path.GetFileName(game.FilePath)), new byte[64]);

        db.StorageLocations.Add(new StorageLocation { Kind = StorageKind.Games, Path = otherRoot, IsPrimary = true });
        await db.SaveChangesAsync();

        Assert.Empty(await new LibraryHealthService(db).FindInOtherRootsAsync(game.Id));
    }

    [Fact]
    public async Task No_tracked_root_means_no_candidates()
    {
        var (db, game, _) = await SetupAsync();
        Assert.Empty(await new LibraryHealthService(db).FindInOtherRootsAsync(game.Id));
        Assert.Empty(await new LibraryHealthService(db).FindInOtherRootsAsync(Guid.NewGuid()));
    }
}
