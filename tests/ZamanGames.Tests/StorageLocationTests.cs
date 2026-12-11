using Microsoft.EntityFrameworkCore;
using ZamanGames.Application.Library;
using ZamanGames.Application.Storage;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Tests;

public sealed class StorageLocationTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-storage-{Guid.NewGuid():N}");
    private readonly string _dbPath;

    public StorageLocationTests()
    {
        Directory.CreateDirectory(_root);
        _dbPath = Path.Combine(_root, "storage.db");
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
    public async Task Adding_the_first_root_makes_it_primary_and_the_second_does_not()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);

        Assert.Equal(StorageAddResult.Added, await service.AddAsync(NewFolder("a")));
        Assert.Equal(StorageAddResult.Added, await service.AddAsync(NewFolder("b")));

        var roots = await service.ListAsync();
        Assert.Equal(2, roots.Count);
        Assert.True(roots[0].IsPrimary);
        Assert.False(roots[1].IsPrimary);
        Assert.True(roots[1].Priority > roots[0].Priority);
    }

    [Fact]
    public async Task The_same_folder_is_never_tracked_twice()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);
        var folder = NewFolder("dupe");

        Assert.Equal(StorageAddResult.Added, await service.AddAsync(folder));
        Assert.Equal(StorageAddResult.AlreadyTracked, await service.AddAsync(folder));
        Assert.Equal(StorageAddResult.AlreadyTracked, await service.AddAsync(folder + Path.DirectorySeparatorChar));

        Assert.Single(await service.ListAsync());
    }

    [Fact]
    public async Task A_folder_that_does_not_exist_is_refused_instead_of_tracked()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);

        Assert.Equal(StorageAddResult.NotADirectory, await service.AddAsync(Path.Combine(_root, "missing")));
        Assert.Equal(StorageAddResult.EmptyPath, await service.AddAsync("   "));
        Assert.Equal(StorageAddResult.EmptyPath, await service.AddAsync(null));

        Assert.Empty(await service.ListAsync());
    }

    [Fact]
    public async Task Removing_the_primary_root_promotes_the_next_one()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);

        await service.AddAsync(NewFolder("a"));
        await service.AddAsync(NewFolder("b"));

        var first = (await service.ListAsync())[0];
        Assert.True(await service.RemoveAsync(first.Id));

        var roots = await service.ListAsync();
        Assert.Single(roots);
        Assert.True(roots[0].IsPrimary);
        Assert.False(await service.RemoveAsync(first.Id));
    }

    [Fact]
    public async Task Setting_a_primary_clears_the_previous_one()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);

        await service.AddAsync(NewFolder("a"));
        await service.AddAsync(NewFolder("b"));
        var second = (await service.ListAsync()).Single(r => !r.IsPrimary);

        Assert.True(await service.SetPrimaryAsync(second.Id));

        var roots = await service.ListAsync();
        Assert.Single(roots, r => r.IsPrimary);
        Assert.True(roots[0].IsPrimary);
        Assert.Equal(second.Id, roots[0].Id);
    }

    [Fact]
    public async Task A_root_whose_folder_vanished_is_marked_unavailable_and_kept()
    {
        using var db = await NewContextAsync();
        var service = new StorageLocationService(db);
        var gone = NewFolder("usb");
        await service.AddAsync(gone);
        await service.AddAsync(NewFolder("internal"));

        Directory.Delete(gone, recursive: true);

        var check = await service.CheckAsync();
        Assert.Equal(2, check.Total);
        Assert.Equal(1, check.Available);
        Assert.Equal(1, check.Unavailable);

        var roots = await service.ListAsync();
        Assert.Equal(2, roots.Count);
        Assert.False(roots.Single(r => r.Path == gone).IsAvailable);
        Assert.All(roots, r => Assert.NotNull(r.LastCheckedAt));
    }

    [Fact]
    public async Task Scanning_all_roots_imports_each_root_and_reports_the_missing_one()
    {
        using var db = await NewContextAsync();
        db.ConsoleSystems.Add(new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" });
        await db.SaveChangesAsync();

        var first = NewFolder("first");
        var second = NewFolder("second");
        await File.WriteAllBytesAsync(Path.Combine(first, "one.gba"), new byte[16]);
        await File.WriteAllBytesAsync(Path.Combine(second, "two.gba"), new byte[16]);

        var service = new StorageLocationService(db);
        await service.AddAsync(first);
        await service.AddAsync(second);
        var unplugged = NewFolder("unplugged");
        await service.AddAsync(unplugged);
        Directory.Delete(unplugged, recursive: true);

        var summary = await service.ScanAllAsync();

        Assert.Equal(2, summary.Roots);
        Assert.Equal(2, summary.Added);
        Assert.Equal(0, summary.Duplicates);
        Assert.Single(summary.UnavailableRoots);
        Assert.Equal(2, await db.Games.CountAsync());
    }

    [Fact]
    public async Task Scanning_twice_does_not_duplicate_rows()
    {
        using var db = await NewContextAsync();
        db.ConsoleSystems.Add(new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" });
        await db.SaveChangesAsync();

        var folder = NewFolder("only");
        await File.WriteAllBytesAsync(Path.Combine(folder, "one.gba"), new byte[16]);

        var service = new StorageLocationService(db);
        await service.AddAsync(folder);

        await service.ScanAllAsync();
        var second = await service.ScanAllAsync();

        Assert.Equal(0, second.Added);
        Assert.Equal(1, second.Duplicates);
        Assert.Equal(1, await db.Games.CountAsync());
    }

    [Fact]
    public async Task Each_root_reports_how_many_games_live_under_it()
    {
        using var db = await NewContextAsync();
        var console = new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var first = NewFolder("first");
        var second = NewFolder("second");
        var neighbour = NewFolder("first-extra");

        void AddGame(string path) => db.Games.Add(new Game
        {
            Title = Path.GetFileNameWithoutExtension(path),
            ConsoleSystemId = console.Id,
            FilePath = path,
            FileFormat = "gba",
            FileSizeBytes = 16,
        });

        AddGame(Path.Combine(first, "a.gba"));
        AddGame(Path.Combine(first, "b.gba"));
        AddGame(Path.Combine(second, "c.gba"));
        AddGame(Path.Combine(neighbour, "d.gba"));
        await db.SaveChangesAsync();

        var service = new StorageLocationService(db);
        await service.AddAsync(first);
        await service.AddAsync(second);

        var roots = await service.ListAsync();
        Assert.Equal(2, roots.Single(r => r.Path == first).GameCount);
        Assert.Equal(1, roots.Single(r => r.Path == second).GameCount);
    }

    [Fact]
    public async Task A_root_does_not_claim_a_folder_that_only_shares_its_name_prefix()
    {
        using var db = await NewContextAsync();
        var console = new ConsoleSystem { Slug = "gba", NameEn = "Game Boy Advance", NameAr = "جيم بوي أدفانس" };
        db.ConsoleSystems.Add(console);
        await db.SaveChangesAsync();

        var root = NewFolder("lib");
        var lookalike = NewFolder("lib2");
        db.Games.Add(new Game
        {
            Title = "outside",
            ConsoleSystemId = console.Id,
            FilePath = Path.Combine(lookalike, "x.gba"),
            FileFormat = "gba",
            FileSizeBytes = 16,
        });
        await db.SaveChangesAsync();

        var service = new StorageLocationService(db);
        await service.AddAsync(root);

        Assert.Equal(0, (await service.ListAsync()).Single().GameCount);
    }

    [Fact]
    public async Task Scanning_can_be_cancelled_between_roots()
    {
        using var db = await NewContextAsync();
        var folder = NewFolder("cancel");
        await File.WriteAllBytesAsync(Path.Combine(folder, "one.gba"), new byte[16]);

        var service = new StorageLocationService(db);
        await service.AddAsync(folder);

        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.ScanAllAsync(null, cancellation.Token));
        Assert.Equal(0, await db.Games.CountAsync());
    }
}
