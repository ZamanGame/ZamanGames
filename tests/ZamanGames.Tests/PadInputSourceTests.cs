using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Emulation.Input;
using ZamanGames.Application.Input;
using ZamanGames.Database;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Tests;

/// <summary>
/// The pad reaches the core through the same callback the keyboard uses. These tests drive a pad fed
/// from code and read the answer the core's router would give, so the path is proven end to end
/// without a device.
/// </summary>
public sealed class PadInputSourceTests
{
    [Fact]
    public void A_button_pressed_on_the_pad_arrives_at_the_core_with_its_libretro_id()
    {
        var pad = new FakePadSource();
        var router = new LibretroInputRouter(new PadInputSource(pad));

        pad.Press(RetroJoypadId.A);
        router.Poll();

        Assert.True(router.Current(0).IsPressed(RetroJoypadId.A));
        Assert.False(router.Current(0).IsPressed(RetroJoypadId.B));

        // The core asks by id, and gets the same answer as the snapshot.
        Assert.Equal(1, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.A));
        Assert.Equal(0, router.State(0, RetroDevice.Joypad, 0, RetroJoypadId.B));
    }

    [Fact]
    public void Releasing_the_button_clears_it_on_the_next_frame()
    {
        var pad = new FakePadSource();
        var router = new LibretroInputRouter(new PadInputSource(pad));

        pad.Press(RetroJoypadId.Start);
        router.Poll();
        Assert.True(router.Current(0).IsPressed(RetroJoypadId.Start));

        pad.Release(RetroJoypadId.Start);
        router.Poll();
        Assert.False(router.Current(0).IsPressed(RetroJoypadId.Start));
    }

    [Fact]
    public void Keyboard_and_pad_work_in_the_same_session()
    {
        var pad = new FakePadSource();
        var keyboard = new KeyboardInputSource();
        var router = new LibretroInputRouter(
            new CombinedInputSource(keyboard, new PadInputSource(pad)));

        keyboard.Press("X"); // the default map binds X to the pad's A button
        pad.Press(RetroJoypadId.Start);
        router.Poll();

        Assert.True(router.Current(0).IsPressed(RetroJoypadId.A), "the key bound to A should be held");
        Assert.True(router.Current(0).IsPressed(RetroJoypadId.Start), "the pad button should be held");

        pad.Release(RetroJoypadId.Start);
        router.Poll();
        Assert.True(router.Current(0).IsPressed(RetroJoypadId.A));
        Assert.False(router.Current(0).IsPressed(RetroJoypadId.Start));
    }

    [Fact]
    public void A_disconnected_pad_reports_nothing_even_if_a_button_was_held()
    {
        var pad = new FakePadSource();
        var source = new PadInputSource(pad);
        pad.Press(RetroJoypadId.X);
        Assert.True(source.Poll(0).IsPressed(RetroJoypadId.X));

        pad.Disconnect();
        Assert.Equal(RetroPadState.Empty, source.Poll(0));
    }

    [Fact]
    public void A_button_outside_the_pad_range_is_ignored_rather_than_shifting_badly()
    {
        var pad = new FakePadSource();
        var source = new PadInputSource(pad);
        pad.Press(99);

        Assert.Equal(RetroPadState.Empty, source.Poll(0));
    }

    [Fact]
    public async Task A_pad_is_recorded_once_and_marked_disconnected_when_it_goes_away()
    {
        var root = Path.Combine(Path.GetTempPath(), $"zaman-devices-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        try
        {
            var db = new ZamanDbContext(new DbContextOptionsBuilder<ZamanDbContext>()
                .UseSqlite($"Data Source={Path.Combine(root, "devices.db")}")
                .Options);
            await using var _ = db;
            await db.Database.MigrateAsync();

            var pad = new FakePadSource("xinput", "Wireless Controller");
            var registry = new ControllerDeviceRegistry(db);

            var first = await registry.SyncAsync(pad);
            var again = await registry.SyncAsync(pad);
            Assert.Equal(first, again);

            var connected = await db.ControllerDevices.AsNoTracking().SingleAsync();
            Assert.Equal("Wireless Controller", connected.Name);
            Assert.Equal(ControllerApi.XInput, connected.Api);
            Assert.True(connected.IsConnected);

            pad.Disconnect();
            await registry.SyncAsync(pad);

            var afterUnplug = await db.ControllerDevices.AsNoTracking().SingleAsync();
            Assert.False(afterUnplug.IsConnected);
        }
        finally
        {
            // Windows keeps the SQLite file open until the pool is cleared, and the delete then
            // fails with a sharing violation that Linux never shows. Clearing first makes the
            // cleanup work on both.
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
