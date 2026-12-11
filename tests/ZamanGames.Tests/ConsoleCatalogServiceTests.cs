using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

public sealed class ConsoleCatalogServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-consoles-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public ConsoleCatalogServiceTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "consoles.db");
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

    private static void AddSystem(ZamanDbContext db, string slug, string nameAr, int order, SupportStatus status) =>
        db.ConsoleSystems.Add(new ConsoleSystem
        {
            Slug = slug,
            NameEn = slug,
            NameAr = nameAr,
            Manufacturer = "Test",
            SortOrder = order,
            SupportStatus = status,
        });

    [Fact]
    public async Task Consoles_come_back_in_the_owner_order()
    {
        using var db = await NewContextAsync();
        AddSystem(db, "gba", "جيم بوي أدفانس", 28, SupportStatus.Planned);
        AddSystem(db, "ps1", "بلايستيشن", 1, SupportStatus.Supported);
        AddSystem(db, "nes", "نينتندو", 20, SupportStatus.Planned);
        await db.SaveChangesAsync();

        var rows = await new ConsoleCatalogService(db).ListAsync();

        Assert.Equal(new[] { "ps1", "nes", "gba" }, rows.Select(r => r.Slug).ToArray());
    }

    [Fact]
    public async Task Each_console_reports_how_many_games_it_holds_and_zero_when_empty()
    {
        using var db = await NewContextAsync();
        var ps1 = new ConsoleSystem { Slug = "ps1", NameEn = "PlayStation", NameAr = "بلايستيشن", SortOrder = 1 };
        var snes = new ConsoleSystem { Slug = "snes", NameEn = "Super Nintendo", NameAr = "سوبر نينتندو", SortOrder = 21 };
        db.ConsoleSystems.AddRange(ps1, snes);
        await db.SaveChangesAsync();

        db.Games.Add(new Game { Title = "A", ConsoleSystemId = ps1.Id, FilePath = "/a.iso", FileFormat = "iso", FileSizeBytes = 1 });
        db.Games.Add(new Game { Title = "B", ConsoleSystemId = ps1.Id, FilePath = "/b.iso", FileFormat = "iso", FileSizeBytes = 1 });
        await db.SaveChangesAsync();

        var rows = await new ConsoleCatalogService(db).ListAsync();

        Assert.Equal(2, rows.Single(r => r.Slug == "ps1").GameCount);
        Assert.Equal(0, rows.Single(r => r.Slug == "snes").GameCount);
        Assert.Equal(1, await new ConsoleCatalogService(db).CountWithGamesAsync());
    }

    [Fact]
    public async Task The_status_shown_is_the_catalog_status_not_a_promise()
    {
        using var db = await NewContextAsync();
        AddSystem(db, "ps3", "بلايستيشن 3", 3, SupportStatus.InDevelopment);
        AddSystem(db, "xbox", "إكس بوكس", 10, SupportStatus.Planned);
        AddSystem(db, "nes", "نينتندو", 20, SupportStatus.Experimental);
        await db.SaveChangesAsync();

        var rows = await new ConsoleCatalogService(db).ListAsync();

        Assert.Equal(SupportStatus.InDevelopment, rows.Single(r => r.Slug == "ps3").Status);
        Assert.Equal(SupportStatus.Planned, rows.Single(r => r.Slug == "xbox").Status);
        Assert.Equal(SupportStatus.Experimental, rows.Single(r => r.Slug == "nes").Status);
    }
}
