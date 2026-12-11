using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

public sealed class GameMetadataTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-meta-{Guid.NewGuid():N}");

    public GameMetadataTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private async Task<(ZamanDbContext Db, Game Game)> SetupAsync()
    {
        var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_root, "meta.db")}").Options);
        await db.Database.MigrateAsync();

        var console = new ConsoleSystem { Slug = "ps1", NameEn = "PlayStation", NameAr = "بلايستيشن" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var game = new Game
        {
            Title = "Old name",
            ConsoleSystemId = console.Id,
            FilePath = Path.Combine(_root, "game.chd"),
            FileFormat = "chd",
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return (db, game);
    }

    private string WritePng(string name)
    {
        var path = Path.Combine(_root, name);
        File.WriteAllBytes(path, new byte[] { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4 });
        return path;
    }

    [Fact]
    public async Task Rename_trims_and_saves_the_new_title()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);

        var result = await service.RenameAsync(game.Id, "  Crash Bandicoot  ");

        Assert.True(result.Ok);
        var reloaded = await db.Games.AsNoTracking().SingleAsync(g => g.Id == game.Id);
        Assert.Equal("Crash Bandicoot", reloaded.Title);
    }

    [Fact]
    public async Task Rename_refuses_an_empty_title_and_leaves_the_row_alone()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);

        var result = await service.RenameAsync(game.Id, "   ");

        Assert.False(result.Ok);
        Assert.Equal("library.edit.titleRequired", result.MessageKey);
        var reloaded = await db.Games.AsNoTracking().SingleAsync(g => g.Id == game.Id);
        Assert.Equal("Old name", reloaded.Title);
    }

    [Fact]
    public async Task Rename_refuses_an_unknown_game()
    {
        var (db, _) = await SetupAsync();
        var service = new GameMetadataService(db);

        var result = await service.RenameAsync(Guid.NewGuid(), "Anything");

        Assert.False(result.Ok);
        Assert.Equal("library.edit.gameNotFound", result.MessageKey);
    }

    [Fact]
    public async Task Importing_artwork_copies_it_into_the_library_folder_and_marks_it_primary()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);
        var source = WritePng("cover.png");
        var artworkRoot = Path.Combine(_root, "artwork");

        var result = await service.ImportArtworkAsync(game.Id, source, artworkRoot);

        Assert.True(result.Ok);
        Assert.NotNull(result.Value);
        Assert.True(File.Exists(result.Value));
        Assert.StartsWith(artworkRoot, result.Value);
        Assert.NotEqual(source, result.Value);

        var artwork = await db.GameArtwork.AsNoTracking().SingleAsync(a => a.GameId == game.Id);
        Assert.Equal(ArtworkKind.Cover, artwork.Kind);
        Assert.True(artwork.IsPrimary);
        Assert.Equal("user", artwork.Source);
    }

    [Fact]
    public async Task Importing_a_second_cover_keeps_one_primary_and_leaves_the_first_file_on_disk()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);
        var artworkRoot = Path.Combine(_root, "artwork");

        var first = await service.ImportArtworkAsync(game.Id, WritePng("cover1.png"), artworkRoot);
        var second = await service.ImportArtworkAsync(game.Id, WritePng("cover2.jpg"), artworkRoot);

        Assert.True(first.Ok);
        Assert.True(second.Ok);
        var rows = await db.GameArtwork.AsNoTracking().Where(a => a.GameId == game.Id).ToListAsync();
        Assert.Equal(2, rows.Count);
        Assert.Single(rows, a => a.IsPrimary);
        Assert.True(File.Exists(first.Value));
        Assert.True(File.Exists(second.Value));
    }

    [Fact]
    public async Task Importing_an_unsupported_format_is_refused()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);
        var source = Path.Combine(_root, "cover.txt");
        await File.WriteAllTextAsync(source, "not an image");

        var result = await service.ImportArtworkAsync(game.Id, source, Path.Combine(_root, "artwork"));

        Assert.False(result.Ok);
        Assert.Equal("library.edit.artworkFormat", result.MessageKey);
        Assert.Equal(0, await db.GameArtwork.CountAsync());
    }

    [Fact]
    public async Task Importing_a_missing_file_is_refused()
    {
        var (db, game) = await SetupAsync();
        var service = new GameMetadataService(db);

        var result = await service.ImportArtworkAsync(game.Id, Path.Combine(_root, "nope.png"), Path.Combine(_root, "artwork"));

        Assert.False(result.Ok);
        Assert.Equal("library.edit.artworkMissing", result.MessageKey);
    }
}
