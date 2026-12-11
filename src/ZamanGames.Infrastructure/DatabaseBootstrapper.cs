using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;

namespace ZamanGames.Infrastructure;

public enum DatabaseBootstrapOutcome
{
    Created = 0,
    Migrated = 1,
    AlreadyCurrent = 2,
    BackedUpButMigrationFailed = 3,
    Failed = 4,
}

public sealed record DatabaseBootstrapResult(
    DatabaseBootstrapOutcome Outcome,
    string? BackupPath,
    string? ErrorCode,
    string? Detail)
{
    public bool Usable => Outcome is DatabaseBootstrapOutcome.Created
        or DatabaseBootstrapOutcome.Migrated
        or DatabaseBootstrapOutcome.AlreadyCurrent;
}

/// <summary>
/// Opens the user database, backs it up before any migration, and applies pending
/// migrations. A failure never deletes or replaces the user's data file.
/// </summary>
public sealed class DatabaseBootstrapper
{
    private readonly Func<string, ZamanDbContext> _contextFactory;

    public DatabaseBootstrapper(Func<string, ZamanDbContext> contextFactory)
    {
        _contextFactory = contextFactory ?? throw new ArgumentNullException(nameof(contextFactory));
    }

    public DatabaseBootstrapResult Bootstrap(string databasePath, string backupDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(backupDirectory);

        var existedBefore = File.Exists(databasePath);
        string? backupPath = null;

        try
        {
            var directory = Path.GetDirectoryName(databasePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (existedBefore)
            {
                Directory.CreateDirectory(backupDirectory);
                backupPath = Path.Combine(
                    backupDirectory,
                    $"{Path.GetFileNameWithoutExtension(databasePath)}-{DateTime.UtcNow:yyyyMMdd-HHmmss}.db");
                File.Copy(databasePath, backupPath, overwrite: false);
            }

            using var db = _contextFactory(databasePath);
            var pending = db.Database.GetPendingMigrations().ToList();
            if (pending.Count == 0)
            {
                return new DatabaseBootstrapResult(
                    existedBefore ? DatabaseBootstrapOutcome.AlreadyCurrent : DatabaseBootstrapOutcome.Created,
                    backupPath, null, null);
            }

            db.Database.Migrate();
            return new DatabaseBootstrapResult(
                existedBefore ? DatabaseBootstrapOutcome.Migrated : DatabaseBootstrapOutcome.Created,
                backupPath, null, $"applied {pending.Count} migration(s)");
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return new DatabaseBootstrapResult(
                existedBefore ? DatabaseBootstrapOutcome.BackedUpButMigrationFailed : DatabaseBootstrapOutcome.Failed,
                backupPath,
                "DATABASE_BOOTSTRAP_FAILED",
                ex.Message);
        }
    }
}
