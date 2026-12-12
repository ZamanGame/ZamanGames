using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Input;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// The input layer, driven by a pad fed from code. Everything a real pad would drive is exercised
/// here: capture, binding, refusal of a duplicate button, and the one-line self check.
/// </summary>
public sealed class PadBindingTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-padbind-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public PadBindingTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "bind.db");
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

    private async Task<(ZamanDbContext Db, ControllerProfile Profile)> SeedAsync()
    {
        var db = await NewContextAsync();
        var profile = new ControllerProfile
        {
            Name = "pad",
            Scope = ControllerProfileScope.Global,
            MappingJson = "{\"B\":0}",
            IsDefault = true,
        };
        db.ControllerProfiles.Add(profile);
        await db.SaveChangesAsync();
        return (db, profile);
    }

    [Fact]
    public async Task A_captured_press_binds_the_action_to_that_button()
    {
        var (db, profile) = await SeedAsync();
        await using var _ = db;
        var pad = new FakePadSource();
        var service = new PadBindingService(db, pad);

        var capture = service.CaptureAsync(TimeSpan.FromSeconds(5));
        pad.Press(8);
        var button = await capture;

        Assert.Equal(8u, button);
        Assert.Equal(BindResult.Bound, await service.BindAsync(profile.Id, "A", button!.Value));

        var mapping = await service.ReadAsync(profile.Id);
        Assert.Equal(8u, mapping["A"]);
        Assert.Equal(0u, mapping["B"]);
    }

    [Fact]
    public async Task A_button_already_used_by_another_action_is_refused()
    {
        var (db, profile) = await SeedAsync();
        await using var _ = db;
        var service = new PadBindingService(db, new FakePadSource());

        var result = await service.BindAsync(profile.Id, "A", 0);

        Assert.Equal(BindResult.ButtonAlreadyUsed, result);
        var mapping = await service.ReadAsync(profile.Id);
        Assert.False(mapping.ContainsKey("A"));
    }

    [Fact]
    public async Task Rebinding_the_same_action_moves_it_without_a_clash()
    {
        var (db, profile) = await SeedAsync();
        await using var _ = db;
        var service = new PadBindingService(db, new FakePadSource());

        Assert.Equal(BindResult.Bound, await service.BindAsync(profile.Id, "B", 3));

        var mapping = await service.ReadAsync(profile.Id);
        Assert.Equal(3u, mapping["B"]);
        Assert.Single(mapping);
    }

    [Fact]
    public async Task A_capture_that_times_out_binds_nothing()
    {
        var (db, profile) = await SeedAsync();
        await using var _ = db;
        var service = new PadBindingService(db, new FakePadSource());

        var button = await service.CaptureAsync(TimeSpan.FromMilliseconds(120));

        Assert.Null(button);
        Assert.Single(await service.ReadAsync(profile.Id));
    }

    [Fact]
    public async Task A_capture_stops_listening_after_it_returns()
    {
        var (db, _) = await SeedAsync();
        await using var __ = db;
        var pad = new FakePadSource();
        var service = new PadBindingService(db, pad);

        var capture = service.CaptureAsync(TimeSpan.FromSeconds(5));
        pad.Press(4);
        Assert.Equal(4u, await capture);

        // A second press after the capture finished must not resurrect the finished task.
        pad.Press(9);
        Assert.Equal(4u, await capture);
    }

    [Fact]
    public async Task The_self_check_reports_only_what_the_pad_reported()
    {
        var (db, _) = await SeedAsync();
        await using var __ = db;
        var pad = new FakePadSource("xinput", "Wireless Controller");
        var service = new PadBindingService(db, pad);

        pad.Press(1);
        pad.Press(2);
        pad.Release(2);

        var line = PadSelfCheckReport.Format(service.SelfCheck(new uint[] { 1, 2, 2 }));

        Assert.Equal("pad: api=xinput device=\"Wireless Controller\" connected=yes seen=2 buttons pressed=[1]", line);
    }

    [Fact]
    public void A_disconnected_pad_reports_nothing_pressed()
    {
        var pad = new FakePadSource("xinput", "gone");
        pad.Disconnect();
        pad.Press(5);

        Assert.Empty(pad.PressedButtons);

        var line = PadSelfCheckReport.Format(
            new PadSelfCheck(pad.Api, pad.DeviceName, pad.IsConnected, 0, pad.PressedButtons.ToList()));
        Assert.Contains("connected=no", line);
        Assert.Contains("seen=no buttons yet", line);
        Assert.Contains("pressed=[none pressed]", line);
    }
}
