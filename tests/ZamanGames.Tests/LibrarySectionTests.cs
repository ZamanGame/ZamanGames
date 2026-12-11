using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Tests;

public sealed class LibrarySectionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-sections-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public LibrarySectionTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "sections.db");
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

    private static async Task<int> AddConsoleAsync(ZamanDbContext db, string slug, int sortOrder)
    {
        var system = new ConsoleSystem
        {
            Slug = slug,
            NameEn = slug.ToUpperInvariant(),
            NameAr = slug,
            Manufacturer = "test",
            SortOrder = sortOrder,
        };
        db.ConsoleSystems.Add(system);
        await db.SaveChangesAsync();
        return system.Id;
    }

    private static async Task AddGameAsync(ZamanDbContext db, string title, int consoleSystemId) =>
        await db.Games.AddAsync(new Game
        {
            Title = title,
            ConsoleSystemId = consoleSystemId,
            FilePath = $"/games/{title}.bin",
            FileFormat = "bin",
            FileSizeBytes = 1,
        });

    [Fact]
    public async Task The_arcade_section_is_empty_and_says_zero_when_there_are_no_arcade_games()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb", 10);
        await AddGameAsync(db, "Libbet", gb);
        await db.SaveChangesAsync();

        var section = await new LibrarySectionService(db).ArcadeAsync();

        Assert.True(section.IsEmpty);
        Assert.Equal(0, section.GameCount);
    }

    [Fact]
    public async Task The_arcade_section_lists_only_arcade_games()
    {
        await using var db = await NewContextAsync();
        var arcade = await AddConsoleAsync(db, LibrarySectionService.ArcadeSlug, 1);
        var gb = await AddConsoleAsync(db, "gb", 10);
        await AddGameAsync(db, "Metal Slug", arcade);
        await AddGameAsync(db, "Libbet", gb);
        await db.SaveChangesAsync();

        var section = await new LibrarySectionService(db).ArcadeAsync();

        Assert.Single(section.Rows);
        Assert.Equal("Metal Slug", section.Rows[0].Title);
        Assert.Equal(1, section.GameCount);
    }

    [Fact]
    public async Task The_era_timeline_lists_consoles_in_catalog_order_with_their_counts()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb", 10);
        var ps3 = await AddConsoleAsync(db, "ps3", 3);
        await AddGameAsync(db, "Libbet", gb);
        await AddGameAsync(db, "God of War III", ps3);
        await AddGameAsync(db, "Another", gb);
        await db.SaveChangesAsync();

        var section = await new LibrarySectionService(db).EraAsync();

        Assert.Equal(2, section.Rows.Count);
        Assert.Equal("PS3", section.Rows[0].Title);
        Assert.Equal(2, section.Rows[1].GameCount);
        Assert.Equal(3, section.GameCount);
        Assert.Equal(2, section.ConsoleCount);
    }

    [Fact]
    public async Task A_console_with_no_games_is_not_listed_in_the_timeline()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb", 10);
        await AddConsoleAsync(db, "snes", 5);
        await AddGameAsync(db, "Libbet", gb);
        await db.SaveChangesAsync();

        var section = await new LibrarySectionService(db).EraAsync();

        Assert.Single(section.Rows);
        Assert.Equal("GB", section.Rows[0].Title);
    }

    [Fact]
    public async Task The_timeline_shows_four_titles_and_counts_the_rest()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb", 10);
        foreach (var title in new[] { "a", "b", "c", "d", "e", "f" })
        {
            await AddGameAsync(db, title, gb);
        }

        await db.SaveChangesAsync();

        var section = await new LibrarySectionService(db).EraAsync();

        Assert.Contains("a · b · c · d", section.Rows[0].Detail);
        Assert.Contains("+2", section.Rows[0].Detail);
    }

    [Fact]
    public async Task An_empty_library_produces_an_empty_timeline_rather_than_invented_rows()
    {
        await using var db = await NewContextAsync();

        var section = await new LibrarySectionService(db).EraAsync();

        Assert.True(section.IsEmpty);
        Assert.Equal(0, section.GameCount);
        Assert.Equal(0, section.ConsoleCount);
    }
}
