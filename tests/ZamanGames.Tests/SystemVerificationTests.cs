using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// A console is called supported because a game ran on it, not because someone said so. These tests
/// hold that line: a short run records nothing, a real run records one row and promotes the console,
/// and a console with no evidence never becomes supported.
/// </summary>
public sealed class SystemVerificationTests
{
    [Fact]
    public async Task A_real_run_records_the_game_the_core_and_the_frames()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "nes");
        var service = new SystemVerificationService(db);

        var outcome = await service.RecordRunAsync(console.Id, "fceumm", 455, 60.2, gameTitle: "240p Test Suite");

        Assert.True(outcome.Recorded);
        Assert.Null(outcome.RefusedReason);
        var row = await db.CoreVerifications.SingleAsync();
        Assert.Equal("fceumm", row.CoreId);
        Assert.Equal(455, row.FramesDelivered);
        Assert.Equal("240p Test Suite", row.GameTitle);
        Assert.Contains("455 frames", row.Evidence);
    }

    [Fact]
    public async Task A_run_too_short_to_count_is_refused_with_the_reason()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "nes");
        var service = new SystemVerificationService(db);

        var outcome = await service.RecordRunAsync(console.Id, "fceumm", CoreVerification.MinimumFrames - 1, 60);

        Assert.False(outcome.Recorded);
        Assert.Contains("are needed", outcome.RefusedReason);
        Assert.Empty(db.CoreVerifications);
        Assert.Equal(SupportStatus.Planned, (await db.ConsoleSystems.FirstAsync(c => c.Slug == "nes")).SupportStatus);
    }

    [Fact]
    public async Task A_run_without_a_core_is_refused()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "snes");
        var service = new SystemVerificationService(db);

        var outcome = await service.RecordRunAsync(console.Id, "  ", 400, 60);

        Assert.False(outcome.Recorded);
        Assert.Equal("the run has no core", outcome.RefusedReason);
    }

    [Fact]
    public async Task The_first_real_run_moves_the_console_to_supported_and_says_it_did()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "snes");
        var service = new SystemVerificationService(db);

        var first = await service.RecordRunAsync(console.Id, "snes9x", 455, 60.2, gameTitle: "StarWars");
        var second = await service.RecordRunAsync(console.Id, "snes9x", 300, 60.0, gameTitle: "StarWars");

        Assert.True(first.ConsoleBecameSupported);
        Assert.False(second.ConsoleBecameSupported, "the console was already supported");
        Assert.Equal(SupportStatus.Supported, (await db.ConsoleSystems.FirstAsync(c => c.Slug == "snes")).SupportStatus);
        Assert.Equal(2, await db.CoreVerifications.CountAsync());
    }

    [Fact]
    public async Task A_console_with_no_evidence_never_becomes_supported()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var service = new SystemVerificationService(db);

        var changed = await service.ApplyAsync();

        Assert.Equal(0, changed);
        Assert.All(db.ConsoleSystems.ToList(), c => Assert.NotEqual(SupportStatus.Supported, c.SupportStatus));
    }

    [Fact]
    public async Task Apply_brings_a_console_in_line_with_evidence_already_recorded()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "gb");
        db.CoreVerifications.Add(new CoreVerification
        {
            ConsoleSystemId = console.Id,
            CoreId = "mgba",
            FramesDelivered = 600,
            GameTitle = "Libbet",
            VerifiedAtUtc = DateTimeOffset.UtcNow,
        });
        await db.SaveChangesAsync();

        var changed = await new SystemVerificationService(db).ApplyAsync();

        Assert.Equal(1, changed);
        Assert.Equal(SupportStatus.Supported, (await db.ConsoleSystems.FirstAsync(c => c.Slug == "gb")).SupportStatus);
    }

    /// <summary>A throwaway database in its own folder, deleted with the test.</summary>
    private sealed class TempDatabase : IAsyncDisposable
    {
        private TempDatabase(string directory, ZamanDbContext db)
        {
            Directory = directory;
            Db = db;
        }

        public string Directory { get; }

        public ZamanDbContext Db { get; }

        public static async Task<TempDatabase> CreateAsync()
        {
            var directory = Path.Combine(Path.GetTempPath(), $"zaman-verify-{Guid.NewGuid():N}");
            System.IO.Directory.CreateDirectory(directory);
            var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
                .UseSqlite($"Data Source={Path.Combine(directory, "test.db")}")
                .Options);
            await db.Database.EnsureCreatedAsync();
            ConsoleCatalog.Seed(db);
            await db.SaveChangesAsync();
            return new TempDatabase(directory, db);
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            TempFiles.DeleteDirectory(Directory);
        }
    }

    [Fact]
    public async Task A_run_under_wine_is_recorded_but_never_makes_a_console_supported()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "dreamcast");
        var service = new SystemVerificationService(db);

        var outcome = await service.RecordRunAsync(
            console.Id,
            "flycast",
            302,
            59.8,
            gameTitle: "Chroma Circuit",
            environment: VerificationEnvironment.Wine);

        Assert.True(outcome.Recorded, "the run still happened, so it is still recorded");
        Assert.False(outcome.ConsoleBecameSupported);
        var row = await db.CoreVerifications.SingleAsync();
        Assert.Equal(VerificationEnvironment.Wine, row.Environment);
        Assert.Contains("not native Windows", row.Evidence);
        Assert.NotEqual(SupportStatus.Supported, (await db.ConsoleSystems.FirstAsync(c => c.Slug == "dreamcast")).SupportStatus);
    }

    [Fact]
    public async Task Apply_takes_back_a_supported_status_that_only_wine_proved()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "dreamcast");
        console.SupportStatus = SupportStatus.Supported;
        db.CoreVerifications.Add(new CoreVerification
        {
            ConsoleSystemId = console.Id,
            CoreId = "flycast",
            FramesDelivered = 302,
            GameTitle = "Chroma Circuit",
            VerifiedAtUtc = DateTimeOffset.UtcNow,
            Environment = VerificationEnvironment.Wine,
        });
        await db.SaveChangesAsync();

        var changed = await new SystemVerificationService(db).ApplyAsync();

        Assert.Equal(1, changed);
        Assert.Equal(
            SupportStatus.InDevelopment,
            (await db.ConsoleSystems.FirstAsync(c => c.Slug == "dreamcast")).SupportStatus);
        Assert.Equal(1, await db.CoreVerifications.CountAsync());
    }

    [Fact]
    public async Task Apply_keeps_a_console_supported_when_a_native_windows_run_proved_it()
    {
        await using var fixture = await TempDatabase.CreateAsync();
        var db = fixture.Db;
        var console = await db.ConsoleSystems.FirstAsync(c => c.Slug == "nes");
        db.CoreVerifications.Add(new CoreVerification
        {
            ConsoleSystemId = console.Id,
            CoreId = "fceumm",
            FramesDelivered = 455,
            GameTitle = "240p Test Suite",
            VerifiedAtUtc = DateTimeOffset.UtcNow,
            Environment = VerificationEnvironment.WindowsNative,
        });
        await db.SaveChangesAsync();

        await new SystemVerificationService(db).ApplyAsync();

        Assert.Equal(
            SupportStatus.Supported,
            (await db.ConsoleSystems.FirstAsync(c => c.Slug == "nes")).SupportStatus);
    }
}
