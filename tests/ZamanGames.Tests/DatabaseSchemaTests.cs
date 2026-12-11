using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// Applies the real migrations to a real SQLite file and round-trips data through
/// the schema. This is the gate for "the database design works", not a mock.
/// </summary>
public sealed class DatabaseSchemaTests : IDisposable
{
    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"zaman-db-{Guid.NewGuid():N}.db");

    private ZamanDbContext NewContext() =>
        new(new DbContextOptionsBuilder<ZamanDbContext>()
            .UseSqlite($"Data Source={_dbPath}")
            .Options);

    public void Dispose()
    {
        if (File.Exists(_dbPath))
        {
            File.Delete(_dbPath);
        }
    }

    [Fact]
    public void Migrations_create_the_full_schema()
    {
        using var db = NewContext();
        db.Database.Migrate();

        var tables = db.Database
            .SqlQueryRaw<string>("SELECT name AS Value FROM sqlite_master WHERE type='table'")
            .ToList()
            .Where(n => !n.StartsWith("sqlite_", StringComparison.Ordinal) && !n.StartsWith("__", StringComparison.Ordinal))
            .ToList();

        Assert.True(tables.Count == 24, $"tables={tables.Count}: {string.Join(",", tables.OrderBy(x => x))}");
        Assert.Contains("Games", tables);
        Assert.Contains("CoreRegistry", tables);
        Assert.Contains("StorageLocations", tables);
        Assert.Contains("SaveFiles", tables);
    }

    [Fact]
    public void Game_with_core_mapping_favorite_and_history_round_trips()
    {
        using (var db = NewContext())
        {
            db.Database.Migrate();

            var ps3 = new ConsoleSystem
            {
                Slug = "ps3",
                NameEn = "PlayStation 3",
                NameAr = "بلايستيشن 3",
                Manufacturer = "Sony",
                SortOrder = 3,
                SupportStatus = SupportStatus.InDevelopment,
            };
            db.ConsoleSystems.Add(ps3);
            db.SaveChanges();

            var engine = new EmulatorEngine
            {
                Slug = "rpcs3",
                DisplayName = "RPCS3",
                IntegrationKind = "ProcessAdapter",
                LicenseName = "GPL-2.0",
                RequiresFirmware = true,
            };
            db.EmulatorEngines.Add(engine);
            db.SaveChanges();

            var core = new CoreRegistryEntry
            {
                EmulatorEngineId = engine.Id,
                CoreId = "rpcs3",
                DisplayName = "RPCS3 (PS3)",
                InstallPath = "/emulators/rpcs3",
                Health = CoreHealthState.Healthy,
            };
            db.CoreRegistry.Add(core);
            db.SaveChanges();

            var game = new Game
            {
                Title = "Test Game",
                ConsoleSystemId = ps3.Id,
                FilePath = "/games/test.iso",
                FileFormat = "iso",
                FileSizeBytes = 1234,
            };
            db.Games.Add(game);
            db.SaveChanges();

            db.GameEngineMappings.Add(new GameEngineMapping { GameId = game.Id, CoreRegistryEntryId = core.Id });
            db.GameFavorites.Add(new GameFavorite { GameId = game.Id });
            db.PlayHistory.Add(new PlayHistory { GameId = game.Id, CoreRegistryEntryId = core.Id, DurationSeconds = 60 });
            db.SaveChanges();
        }

        using (var db = NewContext())
        {
            var game = db.Games.Include(g => g.ConsoleSystem).Single();

            Assert.Equal("Test Game", game.Title);
            Assert.Equal("PlayStation 3", game.ConsoleSystem!.NameEn);
            Assert.Equal(SupportStatus.InDevelopment, game.ConsoleSystem.SupportStatus);
            Assert.Single(db.GameFavorites.Where(f => f.GameId == game.Id));
            Assert.Single(db.GameEngineMappings.Where(m => m.GameId == game.Id));
            Assert.Single(db.PlayHistory.Where(h => h.GameId == game.Id));
        }
    }

    [Fact]
    public void One_game_cannot_have_two_core_mappings()
    {
        using var db = NewContext();
        db.Database.Migrate();

        var system = new ConsoleSystem { Slug = "ps1", NameEn = "PlayStation", NameAr = "بلايستيشن" };
        db.ConsoleSystems.Add(system);
        var engine = new EmulatorEngine { Slug = "duckstation", DisplayName = "DuckStation" };
        db.EmulatorEngines.Add(engine);
        db.SaveChanges();

        var coreA = new CoreRegistryEntry { EmulatorEngineId = engine.Id, CoreId = "duckstation-a", DisplayName = "A" };
        var coreB = new CoreRegistryEntry { EmulatorEngineId = engine.Id, CoreId = "duckstation-b", DisplayName = "B" };
        db.CoreRegistry.AddRange(coreA, coreB);
        var game = new Game { Title = "G", ConsoleSystemId = system.Id, FilePath = "/g.chd", FileFormat = "chd" };
        db.Games.Add(game);
        db.SaveChanges();

        db.GameEngineMappings.Add(new GameEngineMapping { GameId = game.Id, CoreRegistryEntryId = coreA.Id });
        db.SaveChanges();

        db.GameEngineMappings.Add(new GameEngineMapping { GameId = game.Id, CoreRegistryEntryId = coreB.Id });
        Assert.ThrowsAny<DbUpdateException>(() => db.SaveChanges());
    }
}
