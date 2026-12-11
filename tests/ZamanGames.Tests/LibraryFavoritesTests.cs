using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Tests;

public sealed class LibraryFavoritesTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-fav-{Guid.NewGuid():N}");

    public LibraryFavoritesTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    private async Task<(ZamanDbContext Db, Game Game)> SetupAsync()
    {
        var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_root, "fav.db")}").Options);
        await db.Database.MigrateAsync();

        var console = new ConsoleSystem { Slug = "snes", NameEn = "Super Nintendo", NameAr = "سوبر نينتندو" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var game = new Game
        {
            Title = "Super Metroid",
            ConsoleSystemId = console.Id,
            FilePath = Path.Combine(_root, "metroid.sfc"),
            FileFormat = "sfc",
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return (db, game);
    }

    [Fact]
    public async Task Toggling_adds_then_removes_the_favorite()
    {
        var (db, game) = await SetupAsync();
        var service = new LibraryFavoritesService(db);

        Assert.True(await service.ToggleAsync(game.Id));
        Assert.Single(await db.GameFavorites.ToListAsync());

        Assert.False(await service.ToggleAsync(game.Id));
        Assert.Empty(await db.GameFavorites.ToListAsync());
    }

    [Fact]
    public async Task Toggling_an_unknown_game_changes_nothing()
    {
        var (db, _) = await SetupAsync();
        var service = new LibraryFavoritesService(db);

        Assert.Null(await service.ToggleAsync(Guid.NewGuid()));
        Assert.Empty(await db.GameFavorites.ToListAsync());
    }

    [Fact]
    public async Task The_game_row_is_never_modified_by_favoriting()
    {
        var (db, game) = await SetupAsync();
        var service = new LibraryFavoritesService(db);
        var before = await db.Games.AsNoTracking().SingleAsync(g => g.Id == game.Id);

        await service.ToggleAsync(game.Id);

        var after = await db.Games.AsNoTracking().SingleAsync(g => g.Id == game.Id);
        Assert.Equal(before.Title, after.Title);
        Assert.Equal(before.FilePath, after.FilePath);
        Assert.Equal(before.Status, after.Status);
        Assert.Equal(before.AddedAt, after.AddedAt);
    }

    [Fact]
    public async Task Listing_returns_every_favorite_id()
    {
        var (db, game) = await SetupAsync();
        var service = new LibraryFavoritesService(db);
        await service.ToggleAsync(game.Id);

        var favorites = await service.ListAsync();

        Assert.Contains(game.Id, favorites);
        Assert.Single(favorites);
    }
}
