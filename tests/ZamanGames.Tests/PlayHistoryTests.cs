using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Tests;

public sealed class PlayHistoryTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-play-{Guid.NewGuid():N}");

    public PlayHistoryTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    private async Task<(ZamanDbContext Db, Game Game)> SetupAsync()
    {
        var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite($"Data Source={Path.Combine(_root, "play.db")}").Options);
        await db.Database.MigrateAsync();

        var console = new ConsoleSystem { Slug = "ps3", NameEn = "PlayStation 3", NameAr = "بلايستيشن 3" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var game = new Game
        {
            Title = "God of War III",
            ConsoleSystemId = console.Id,
            FilePath = Path.Combine(_root, "gow3.iso"),
            FileFormat = "iso",
        };
        db.Games.Add(game);
        await db.SaveChangesAsync();
        return (db, game);
    }

    [Fact]
    public async Task A_new_library_record_has_no_play_history()
    {
        var (db, game) = await SetupAsync();
        var service = new PlayHistoryService(db);

        Assert.Empty(await service.ForGameAsync(game.Id));
        Assert.Equal(0, await service.CountAsync(game.Id));
    }

    [Fact]
    public async Task A_recorded_session_is_listed_newest_first_with_its_duration()
    {
        var (db, game) = await SetupAsync();
        var service = new PlayHistoryService(db);
        var start = new DateTimeOffset(2026, 12, 11, 20, 0, 0, TimeSpan.FromHours(2));

        var id = await service.RecordStartAsync(game.Id, start);
        Assert.True(await service.RecordEndAsync(id, start.AddMinutes(30), "closed"));
        var second = await service.RecordStartAsync(game.Id, start.AddDays(1));

        var rows = await service.ForGameAsync(game.Id);

        Assert.Equal(2, rows.Count);
        Assert.Equal(start.AddDays(1), rows[0].StartedAt);
        Assert.Equal(start, rows[1].StartedAt);
        Assert.Equal(1800, rows[1].DurationSeconds);
        Assert.Equal("closed", rows[1].ExitReason);
        Assert.Null(rows[0].DurationSeconds);
        Assert.Equal(2, await service.CountAsync(game.Id));
    }

    [Fact]
    public async Task Recording_a_session_for_an_unknown_game_is_refused()
    {
        var (db, _) = await SetupAsync();
        var service = new PlayHistoryService(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.RecordStartAsync(Guid.NewGuid(), DateTimeOffset.UtcNow));
    }

    [Fact]
    public async Task Ending_an_unknown_session_reports_false()
    {
        var (db, _) = await SetupAsync();
        var service = new PlayHistoryService(db);

        Assert.False(await service.RecordEndAsync(4242, DateTimeOffset.UtcNow, "closed"));
    }
}
