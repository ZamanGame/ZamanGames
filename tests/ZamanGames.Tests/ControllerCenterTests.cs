using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Controllers;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// The controller screen writes a dead zone the launch path reads, and can put the standard pad
/// layout in place. Both are checked against the database, not against the screen.
/// </summary>
public sealed class ControllerCenterTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-pad-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public ControllerCenterTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "pad.db");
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

    [Fact]
    public async Task A_dead_zone_inside_the_range_is_saved_and_read_back()
    {
        await using var db = await NewContextAsync();
        var profile = new ControllerProfile { Name = "pad", Scope = ControllerProfileScope.Global, DeadZone = 0.15 };
        db.ControllerProfiles.Add(profile);
        await db.SaveChangesAsync();

        var service = new ControllerCenterService(db);
        var result = await service.SetDeadZoneAsync(profile.Id, 0.28);

        Assert.Equal(DeadZoneResult.Saved, result);
        var row = (await service.MapsAsync()).Single();
        Assert.Equal(0.28, row.DeadZone, 2);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(0.04)]
    [InlineData(0.41)]
    [InlineData(1.5)]
    public async Task A_dead_zone_outside_the_range_is_refused_and_nothing_changes(double value)
    {
        await using var db = await NewContextAsync();
        var profile = new ControllerProfile { Name = "pad", Scope = ControllerProfileScope.Global, DeadZone = 0.15 };
        db.ControllerProfiles.Add(profile);
        await db.SaveChangesAsync();

        var service = new ControllerCenterService(db);
        var result = await service.SetDeadZoneAsync(profile.Id, value);

        Assert.Equal(DeadZoneResult.OutOfRange, result);
        Assert.Equal(0.15, (await service.MapsAsync()).Single().DeadZone, 2);
    }

    [Fact]
    public async Task A_dead_zone_for_a_profile_that_does_not_exist_is_reported_not_guessed()
    {
        await using var db = await NewContextAsync();
        var service = new ControllerCenterService(db);

        Assert.Equal(DeadZoneResult.NotFound, await service.SetDeadZoneAsync(4242, 0.2));
    }

    [Fact]
    public async Task The_standard_map_is_written_once_and_carries_every_pad_button()
    {
        await using var db = await NewContextAsync();
        var service = new ControllerCenterService(db);

        Assert.Equal(1, await service.EnsureDefaultMapAsync());
        Assert.Equal(0, await service.EnsureDefaultMapAsync());

        var row = (await service.MapsAsync()).Single();
        Assert.True(row.IsDefault);
        Assert.Equal(ControllerProfileScope.Global, row.Scope);
        Assert.Equal(ControllerCenterService.StandardButtons.Count, row.ButtonCount);

        var stored = await db.ControllerProfiles.SingleAsync();
        var mapping = ControllerProfileService.ReadMapping(stored)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);
        Assert.Equal(0u, mapping["B"]);
        Assert.Equal(8u, mapping["A"]);
        Assert.Equal(15u, mapping["R3"]);
    }
}
