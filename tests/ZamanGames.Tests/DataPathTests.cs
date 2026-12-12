using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Storage;
using ZamanGames.Database;

namespace ZamanGames.Tests;

/// <summary>
/// Moving a data folder has to carry the files with it. A setting that only remembers a string would
/// leave the cores behind in the old folder, so these tests check the files, not just the row.
/// </summary>
public sealed class DataPathTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-paths-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public DataPathTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "paths.db");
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

    private string NewFolder(string name)
    {
        var path = Path.Combine(_root, name);
        Directory.CreateDirectory(path);
        return path;
    }

    [Fact]
    public async Task Every_folder_is_reported_with_its_default_when_nothing_was_moved()
    {
        await using var db = await NewContextAsync();
        var service = new DataPathService(db);

        var rows = await service.ListAsync();

        Assert.Equal(3, rows.Count);
        Assert.All(rows, row => Assert.False(row.IsOverridden));
        Assert.All(rows, row => Assert.Equal(ZamanDataPaths.DefaultFor(row.Kind), row.CurrentPath));
    }

    [Fact]
    public async Task Moving_a_folder_carries_the_files_and_is_remembered()
    {
        await using var db = await NewContextAsync();
        var service = new DataPathService(db);

        var first = NewFolder("cores-a");
        var second = NewFolder("cores-b");
        Assert.Equal(DataPathChangeResult.Moved, await service.SetAsync(DataPathKind.Cores, first));
        await File.WriteAllTextAsync(Path.Combine(first, "snes9x_libretro.dll"), "core");
        await File.WriteAllTextAsync(Path.Combine(first, "notes.txt"), "x");

        var moved = await service.SetAsync(DataPathKind.Cores, second);

        Assert.Equal(DataPathChangeResult.Moved, moved);
        Assert.True(File.Exists(Path.Combine(second, "snes9x_libretro.dll")));
        Assert.True(File.Exists(Path.Combine(second, "notes.txt")));
        Assert.False(File.Exists(Path.Combine(first, "snes9x_libretro.dll")));

        var rows = await service.ListAsync();
        var cores = rows.Single(row => row.Kind == DataPathKind.Cores);
        Assert.True(cores.IsOverridden);
        Assert.Equal(second, cores.CurrentPath);
        Assert.Equal(2, cores.EntryCount);
    }

    [Fact]
    public async Task A_folder_that_already_has_files_is_refused_and_nothing_moves()
    {
        await using var db = await NewContextAsync();
        var service = new DataPathService(db);

        var first = NewFolder("system-a");
        var busy = NewFolder("system-b");
        await File.WriteAllTextAsync(Path.Combine(busy, "existing.bin"), "x");
        Assert.Equal(DataPathChangeResult.Moved, await service.SetAsync(DataPathKind.System, first));
        await File.WriteAllTextAsync(Path.Combine(first, "scph1001.bin"), "bios");

        var refused = await service.SetAsync(DataPathKind.System, busy);

        Assert.Equal(DataPathChangeResult.TargetNotEmpty, refused);
        Assert.True(File.Exists(Path.Combine(first, "scph1001.bin")));
        Assert.False(File.Exists(Path.Combine(busy, "scph1001.bin")));
        Assert.Equal(first, (await service.ListAsync()).Single(row => row.Kind == DataPathKind.System).CurrentPath);
    }

    [Fact]
    public async Task Going_back_to_the_default_clears_the_override()
    {
        await using var db = await NewContextAsync();
        var service = new DataPathService(db);

        var custom = NewFolder("backups-custom");
        Assert.Equal(DataPathChangeResult.Moved, await service.SetAsync(DataPathKind.Backups, custom));

        var reset = await service.ResetAsync(DataPathKind.Backups);

        Assert.Equal(DataPathChangeResult.Reset, reset);
        var backups = (await service.ListAsync()).Single(row => row.Kind == DataPathKind.Backups);
        Assert.False(backups.IsOverridden);
        Assert.Equal(ZamanDataPaths.DefaultFor(DataPathKind.Backups), backups.CurrentPath);
    }

    [Fact]
    public async Task A_relative_path_and_the_current_path_are_both_refused()
    {
        await using var db = await NewContextAsync();
        var service = new DataPathService(db);

        Assert.Equal(DataPathChangeResult.EmptyPath, await service.SetAsync(DataPathKind.Cores, "  "));
        Assert.Equal(DataPathChangeResult.NotAbsolute, await service.SetAsync(DataPathKind.Cores, "cores"));
        Assert.Equal(
            DataPathChangeResult.SameAsCurrent,
            await service.SetAsync(DataPathKind.Cores, ZamanDataPaths.DefaultFor(DataPathKind.Cores)));
    }
}
