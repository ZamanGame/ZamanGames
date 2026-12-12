using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// The self-check has to pick the right work and only the work that is not already proved: a console
/// with a native Windows row is done, a console with no game on disk cannot be checked, and a console
/// that only ran under Wine still needs its turn.
/// </summary>
public sealed class CoreSelfCheckTests
{
    [Fact]
    public async Task A_console_with_a_native_windows_row_is_not_checked_again()
    {
        await using var fixture = await Fixture.CreateAsync();
        var nes = await fixture.Db.ConsoleSystems.FirstAsync(c => c.Slug == "nes");
        await fixture.AddGameAsync(nes.Id, "240p Test Suite");
        fixture.Db.CoreVerifications.Add(new CoreVerification
        {
            ConsoleSystemId = nes.Id,
            CoreId = "fceumm",
            FramesDelivered = 300,
            GameTitle = "240p Test Suite",
            VerifiedAtUtc = DateTimeOffset.UtcNow,
            Environment = VerificationEnvironment.WindowsNative,
        });
        await fixture.Db.SaveChangesAsync();

        var steps = await new CoreSelfCheckService(fixture.Db).PlanAsync(fixture.CoresRoot);

        Assert.DoesNotContain(steps, s => s.ConsoleSlug == "nes");
    }

    [Fact]
    public async Task A_console_proved_only_under_wine_still_gets_its_turn()
    {
        await using var fixture = await Fixture.CreateAsync();
        var snes = await fixture.Db.ConsoleSystems.FirstAsync(c => c.Slug == "snes");
        await fixture.AddGameAsync(snes.Id, "StarWars");
        fixture.Db.CoreVerifications.Add(new CoreVerification
        {
            ConsoleSystemId = snes.Id,
            CoreId = "snes9x",
            FramesDelivered = 300,
            GameTitle = "StarWars",
            VerifiedAtUtc = DateTimeOffset.UtcNow,
            Environment = VerificationEnvironment.Wine,
        });
        await fixture.Db.SaveChangesAsync();

        var steps = await new CoreSelfCheckService(fixture.Db).PlanAsync(fixture.CoresRoot);

        var step = Assert.Single(steps);
        Assert.Equal("snes", step.ConsoleSlug);
        Assert.Equal("snes9x", step.CoreId);
    }

    [Fact]
    public async Task A_console_with_no_game_on_disk_is_skipped()
    {
        await using var fixture = await Fixture.CreateAsync();
        var gb = await fixture.Db.ConsoleSystems.FirstAsync(c => c.Slug == "gb");
        fixture.Db.Games.Add(new Game
        {
            Title = "Gone",
            ConsoleSystemId = gb.Id,
            FilePath = Path.Combine(fixture.Root, "missing.gb"),
            FileFormat = "gb",
        });
        await fixture.Db.SaveChangesAsync();

        var steps = await new CoreSelfCheckService(fixture.Db).PlanAsync(fixture.CoresRoot);

        Assert.DoesNotContain(steps, s => s.ConsoleSlug == "gb");
    }

    [Fact]
    public async Task A_run_that_returns_non_zero_is_a_failure_and_zero_is_a_pass()
    {
        await using var fixture = await Fixture.CreateAsync();
        var service = new CoreSelfCheckService(fixture.Db);
        var step = new CoreSelfCheckStep("fceumm_libretro.dll", "fceumm", "nes", "Game", "game.nes");

        var passed = await service.RunAsync(step, (_, _) => Task.FromResult(0));
        var failed = await service.RunAsync(step, (_, _) => Task.FromResult(6));

        Assert.True(passed.Passed);
        Assert.False(failed.Passed);
        Assert.Contains("exit code 6", failed.Reason);
    }

    private sealed class Fixture : IAsyncDisposable
    {
        private Fixture(string root, ZamanDbContext db)
        {
            Root = root;
            Db = db;
        }

        public string Root { get; }

        public string CoresRoot => Path.Combine(Root, "cores");

        public ZamanDbContext Db { get; }

        public static async Task<Fixture> CreateAsync()
        {
            var root = Path.Combine(Path.GetTempPath(), $"zaman-selfcheck-{Guid.NewGuid():N}");
            Directory.CreateDirectory(Path.Combine(root, "cores"));
            Directory.CreateDirectory(Path.Combine(root, "games"));
            foreach (var core in new[] { "fceumm_libretro.dll", "snes9x_libretro.dll", "mgba_libretro.dll" })
            {
                await File.WriteAllTextAsync(Path.Combine(root, "cores", core), "not a real core");
            }

            var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
                .UseSqlite($"Data Source={Path.Combine(root, "test.db")}")
                .Options);
            await db.Database.EnsureCreatedAsync();
            ConsoleCatalog.Seed(db);
            await db.SaveChangesAsync();
            return new Fixture(root, db);
        }

        public async Task AddGameAsync(int consoleSystemId, string title)
        {
            var path = Path.Combine(Root, "games", $"{Guid.NewGuid():N}.rom");
            await File.WriteAllTextAsync(path, "rom");
            Db.Games.Add(new Game
            {
                Title = title,
                ConsoleSystemId = consoleSystemId,
                FilePath = path,
                FileFormat = "rom",
            });
            await Db.SaveChangesAsync();
        }

        public async ValueTask DisposeAsync()
        {
            await Db.DisposeAsync();
            try
            {
                Directory.Delete(Root, recursive: true);
            }
            catch (IOException)
            {
                // A locked file on a test cleanup is not worth failing the suite over.
            }
        }
    }
}
