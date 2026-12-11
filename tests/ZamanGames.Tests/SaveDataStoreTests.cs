using ZamanGames.Application.Saves;

namespace ZamanGames.Tests;

public sealed class SaveDataStoreTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-saves-{Guid.NewGuid():N}");
    private readonly Guid _gameId = Guid.NewGuid();

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    [Fact]
    public void A_game_that_never_saved_has_nothing_to_load()
    {
        var store = new SaveDataStore(_root);

        Assert.Null(store.LoadBattery(_gameId));
        Assert.Null(store.DescribeBattery(_gameId));
        Assert.False(File.Exists(store.BatteryPath(_gameId)));
    }

    [Fact]
    public void A_battery_save_comes_back_byte_for_byte()
    {
        var store = new SaveDataStore(_root);
        var data = new byte[] { 1, 2, 3, 4, 5 };

        Assert.Equal(5, store.SaveBattery(_gameId, data));

        Assert.Equal(data, store.LoadBattery(_gameId));
        var info = store.DescribeBattery(_gameId);
        Assert.NotNull(info);
        Assert.Equal(5, info!.SizeBytes);
        Assert.False(info.HasBackup);
    }

    [Fact]
    public void Saving_again_keeps_the_previous_save_as_a_backup()
    {
        var store = new SaveDataStore(_root);
        store.SaveBattery(_gameId, new byte[] { 1, 1, 1 });
        store.SaveBattery(_gameId, new byte[] { 2, 2, 2, 2 });

        Assert.Equal(new byte[] { 2, 2, 2, 2 }, store.LoadBattery(_gameId));
        Assert.Equal(new byte[] { 1, 1, 1 }, File.ReadAllBytes(store.BatteryPath(_gameId) + ".bak"));
        Assert.True(store.DescribeBattery(_gameId)!.HasBackup);
    }

    [Fact]
    public void A_state_slot_round_trips_and_its_backup_is_kept()
    {
        var store = new SaveDataStore(_root);
        store.SaveState(_gameId, new byte[] { 9, 9 });
        store.SaveState(_gameId, new byte[] { 7, 7, 7 });

        Assert.Equal(new byte[] { 7, 7, 7 }, store.LoadState(_gameId));
        Assert.Equal(new byte[] { 9, 9 }, File.ReadAllBytes(store.StatePath(_gameId) + ".bak"));
        Assert.True(store.DescribeState(_gameId)!.HasBackup);
    }

    [Fact]
    public void State_slots_do_not_overwrite_each_other()
    {
        var store = new SaveDataStore(_root);
        store.SaveState(_gameId, new byte[] { 1 }, slot: 0);
        store.SaveState(_gameId, new byte[] { 2 }, slot: 1);

        Assert.Equal(new byte[] { 1 }, store.LoadState(_gameId, slot: 0));
        Assert.Equal(new byte[] { 2 }, store.LoadState(_gameId, slot: 1));
    }

    [Fact]
    public void Deleting_a_state_slot_leaves_the_battery_save_alone()
    {
        var store = new SaveDataStore(_root);
        store.SaveBattery(_gameId, new byte[] { 5, 5, 5 });
        store.SaveState(_gameId, new byte[] { 6, 6 });

        Assert.True(store.DeleteState(_gameId));

        Assert.Null(store.LoadState(_gameId));
        Assert.Equal(new byte[] { 5, 5, 5 }, store.LoadBattery(_gameId));
    }

    [Fact]
    public void Deleting_a_slot_that_was_never_used_reports_nothing_removed()
    {
        var store = new SaveDataStore(_root);

        Assert.False(store.DeleteState(_gameId));
    }

    [Fact]
    public void Two_games_keep_separate_saves()
    {
        var store = new SaveDataStore(_root);
        var other = Guid.NewGuid();

        store.SaveBattery(_gameId, new byte[] { 1 });
        store.SaveBattery(other, new byte[] { 2 });

        Assert.Equal(new byte[] { 1 }, store.LoadBattery(_gameId));
        Assert.Equal(new byte[] { 2 }, store.LoadBattery(other));
    }

    [Fact]
    public void An_empty_root_is_refused_rather_than_writing_somewhere_unexpected()
    {
        Assert.Throws<ArgumentException>(() => new SaveDataStore(""));
        Assert.Throws<ArgumentException>(() => new SaveDataStore("   "));
    }
}
