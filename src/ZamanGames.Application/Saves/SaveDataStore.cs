namespace ZamanGames.Application.Saves;

/// <summary>What one save slot holds on disk, as facts rather than hopes.</summary>
public sealed record SaveFileInfo(string Path, long SizeBytes, DateTimeOffset WrittenAt, bool HasBackup);

/// <summary>
/// Keeps a game's save data on disk: the battery save the core keeps in memory and the state
/// snapshots the user asks for. One file per game per kind, and the previous version is kept as a
/// backup rather than overwritten, because a save lost to a crash is a lost playthrough.
/// </summary>
public sealed class SaveDataStore
{
    private readonly string _root;

    public SaveDataStore(string root)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(root);
        _root = root;
    }

    public string Root => _root;

    /// <summary>The battery save path for a game.</summary>
    public string BatteryPath(Guid gameId) => Path.Combine(_root, $"{gameId:N}.srm");

    /// <summary>The state snapshot path for a game and slot.</summary>
    public string StatePath(Guid gameId, int slot = 0) => Path.Combine(_root, $"{gameId:N}.state{slot}");

    /// <summary>Writes the battery save, keeping the previous one as a backup. Returns bytes written.</summary>
    public int SaveBattery(Guid gameId, ReadOnlySpan<byte> data) => Write(BatteryPath(gameId), data);

    /// <summary>Reads the battery save, or null when the game has never saved.</summary>
    public byte[]? LoadBattery(Guid gameId) => Read(BatteryPath(gameId));

    /// <summary>Writes a state snapshot, keeping the previous one as a backup.</summary>
    public int SaveState(Guid gameId, ReadOnlySpan<byte> data, int slot = 0) =>
        Write(StatePath(gameId, slot), data);

    /// <summary>Reads a state snapshot, or null when the slot is empty.</summary>
    public byte[]? LoadState(Guid gameId, int slot = 0) => Read(StatePath(gameId, slot));

    /// <summary>Describes what is on disk for a game, or null when nothing is.</summary>
    public SaveFileInfo? DescribeBattery(Guid gameId) => Describe(BatteryPath(gameId));

    /// <summary>Describes a state slot, or null when it is empty.</summary>
    public SaveFileInfo? DescribeState(Guid gameId, int slot = 0) => Describe(StatePath(gameId, slot));

    /// <summary>
    /// Removes a state slot and its backup. The battery save is never removed by this call: deleting
    /// a playthrough's progress is not something a cleanup path should be able to do by accident.
    /// </summary>
    public bool DeleteState(Guid gameId, int slot = 0)
    {
        var path = StatePath(gameId, slot);
        var removed = false;
        foreach (var candidate in new[] { path, path + ".bak" })
        {
            if (File.Exists(candidate))
            {
                File.Delete(candidate);
                removed = true;
            }
        }

        return removed;
    }

    private int Write(string path, ReadOnlySpan<byte> data)
    {
        Directory.CreateDirectory(_root);

        if (File.Exists(path))
        {
            var backup = path + ".bak";
            File.Copy(path, backup, overwrite: true);
        }

        using var stream = File.Create(path);
        stream.Write(data);
        return data.Length;
    }

    private static byte[]? Read(string path) => File.Exists(path) ? File.ReadAllBytes(path) : null;

    private static SaveFileInfo? Describe(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        var info = new FileInfo(path);
        return new SaveFileInfo(path, info.Length, info.LastWriteTimeUtc, File.Exists(path + ".bak"));
    }
}
