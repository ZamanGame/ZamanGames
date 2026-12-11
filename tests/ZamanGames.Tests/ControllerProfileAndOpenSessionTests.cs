using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Controllers;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

public sealed class ControllerProfileAndOpenSessionTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-profiles-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public ControllerProfileAndOpenSessionTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "profiles.db");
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

    private static async Task<int> AddConsoleAsync(ZamanDbContext db, string slug)
    {
        var system = new ConsoleSystem { Slug = slug, NameEn = slug, NameAr = slug, Manufacturer = "test" };
        db.ConsoleSystems.Add(system);
        await db.SaveChangesAsync();
        return system.Id;
    }

    private static async Task<Game> AddGameAsync(ZamanDbContext db, int consoleSystemId)
    {
        var game = new Game
        {
            Title = "Test game",
            ConsoleSystemId = consoleSystemId,
            FilePath = "/games/test.gb",
            FileFormat = "gb",
            FileSizeBytes = 1024,
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return game;
    }

    [Fact]
    public async Task With_no_mapping_at_all_the_answer_says_so()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);

        var choice = await new ControllerProfileService(db).ResolveAsync(game.Id, gb);

        Assert.False(choice.Found);
        Assert.Contains("no controller mapping", choice.Reason);
    }

    [Fact]
    public async Task The_global_mapping_is_used_when_nothing_more_specific_exists()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        db.ControllerProfiles.Add(new ControllerProfile { Name = "global", Scope = ControllerProfileScope.Global, IsDefault = true });
        await db.SaveChangesAsync();

        var choice = await new ControllerProfileService(db).ResolveAsync(game.Id, gb);

        Assert.True(choice.Found);
        Assert.Equal(ControllerProfileScope.Global, choice.Level);
        Assert.Equal("global", choice.Profile!.Name);
    }

    [Fact]
    public async Task A_console_mapping_beats_the_global_one()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        db.ControllerProfiles.Add(new ControllerProfile { Name = "global", Scope = ControllerProfileScope.Global, IsDefault = true });
        db.ControllerProfiles.Add(new ControllerProfile { Name = "gameboy", Scope = ControllerProfileScope.Console, ConsoleSystemId = gb });
        await db.SaveChangesAsync();

        var choice = await new ControllerProfileService(db).ResolveAsync(game.Id, gb);

        Assert.Equal(ControllerProfileScope.Console, choice.Level);
        Assert.Equal("gameboy", choice.Profile!.Name);
    }

    [Fact]
    public async Task A_game_mapping_beats_the_console_and_global_ones()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        db.ControllerProfiles.Add(new ControllerProfile { Name = "global", Scope = ControllerProfileScope.Global, IsDefault = true });
        db.ControllerProfiles.Add(new ControllerProfile { Name = "gameboy", Scope = ControllerProfileScope.Console, ConsoleSystemId = gb });
        db.ControllerProfiles.Add(new ControllerProfile { Name = "this game", Scope = ControllerProfileScope.Game, GameId = game.Id });
        await db.SaveChangesAsync();

        var choice = await new ControllerProfileService(db).ResolveAsync(game.Id, gb);

        Assert.Equal(ControllerProfileScope.Game, choice.Level);
        Assert.Equal("this game", choice.Profile!.Name);
    }

    [Fact]
    public async Task A_mapping_for_another_console_is_not_used()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        db.ControllerProfiles.Add(new ControllerProfile { Name = "snes", Scope = ControllerProfileScope.Console, ConsoleSystemId = gb + 1 });
        await db.SaveChangesAsync();

        var choice = await new ControllerProfileService(db).ResolveAsync(game.Id, gb);

        Assert.False(choice.Found);
    }

    [Fact]
    public async Task A_mapping_for_another_game_is_not_used()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        db.ControllerProfiles.Add(new ControllerProfile { Name = "other", Scope = ControllerProfileScope.Game, GameId = Guid.NewGuid() });
        await db.SaveChangesAsync();

        Assert.False((await new ControllerProfileService(db).ResolveAsync(game.Id, gb)).Found);
    }

    [Fact]
    public void A_mapping_is_read_as_key_to_button_pairs()
    {
        var profile = new ControllerProfile { MappingJson = "{\"X\":8,\"Z\":0}" };

        var mapping = ControllerProfileService.ReadMapping(profile);

        Assert.Equal(2, mapping.Count);
        Assert.Contains(mapping, pair => pair.Key == "X" && pair.Value == 8);
    }

    [Fact]
    public void A_mapping_that_cannot_be_read_reports_nothing_rather_than_half_a_pad()
    {
        var profile = new ControllerProfile { MappingJson = "{not json" };

        Assert.Empty(ControllerProfileService.ReadMapping(profile));
        Assert.Empty(ControllerProfileService.ReadMapping(new ControllerProfile { MappingJson = "" }));
    }

    [Fact]
    public async Task A_session_left_open_is_closed_on_the_next_start_with_its_real_duration()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        var started = DateTimeOffset.UtcNow.AddMinutes(-30);
        var history = new PlayHistoryService(db);
        var id = await history.RecordStartAsync(game.Id, started);

        var closed = await history.CloseOpenSessionsAsync(started.AddMinutes(30), "closed when the app started again");

        Assert.Equal(1, closed);
        var row = await db.PlayHistory.SingleAsync(p => p.Id == id);
        Assert.NotNull(row.EndedAt);
        Assert.Equal(1800, row.DurationSeconds);
        Assert.Equal("closed when the app started again", row.ExitReason);
    }

    [Fact]
    public async Task A_session_that_was_closed_properly_is_left_alone()
    {
        await using var db = await NewContextAsync();
        var gb = await AddConsoleAsync(db, "gb");
        var game = await AddGameAsync(db, gb);
        var history = new PlayHistoryService(db);
        var started = DateTimeOffset.UtcNow.AddMinutes(-10);
        var id = await history.RecordStartAsync(game.Id, started);
        await history.RecordEndAsync(id, started.AddMinutes(5), "user stopped");

        var closed = await history.CloseOpenSessionsAsync(DateTimeOffset.UtcNow, "closed when the app started again");

        Assert.Equal(0, closed);
        var row = await db.PlayHistory.SingleAsync(p => p.Id == id);
        Assert.Equal("user stopped", row.ExitReason);
        Assert.Equal(300, row.DurationSeconds);
    }
}
