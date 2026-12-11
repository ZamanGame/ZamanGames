using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Application.Library;

/// <summary>One finished or in-progress launch, as the library shows it.</summary>
public sealed record PlayRecord(DateTimeOffset StartedAt, int? DurationSeconds, string? ExitReason);

/// <summary>
/// Reads and records play history. Nothing here invents a session: a row exists only after the
/// launch pipeline actually reached a running engine, so an empty history means no real play yet.
/// </summary>
public sealed class PlayHistoryService
{
    private readonly ZamanDbContext _db;

    public PlayHistoryService(ZamanDbContext db) => _db = db;

    public async Task<IReadOnlyList<PlayRecord>> ForGameAsync(
        Guid gameId,
        int limit = 10,
        CancellationToken cancellationToken = default)
    {
        // SQLite cannot ORDER BY a DateTimeOffset column, so the newest rows are taken by the
        // monotonic id and then ordered on the client.
        var rows = await _db.PlayHistory
            .Where(h => h.GameId == gameId)
            .OrderByDescending(h => h.Id)
            .Take(limit)
            .Select(h => new PlayRecord(h.StartedAt, h.DurationSeconds, h.ExitReason))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        return rows.OrderByDescending(r => r.StartedAt).ToList();
    }

    public Task<int> CountAsync(Guid gameId, CancellationToken cancellationToken = default) =>
        _db.PlayHistory.CountAsync(h => h.GameId == gameId, cancellationToken);

    /// <summary>Records a session that reached a running engine. The caller owns the start time.</summary>
    public async Task<long> RecordStartAsync(
        Guid gameId,
        DateTimeOffset startedAt,
        int? coreRegistryEntryId = null,
        CancellationToken cancellationToken = default)
    {
        var gameExists = await _db.Games.AnyAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (!gameExists)
        {
            throw new InvalidOperationException("Cannot record play history for a game that is not in the library.");
        }

        var row = new PlayHistory
        {
            GameId = gameId,
            StartedAt = startedAt,
            CoreRegistryEntryId = coreRegistryEntryId,
        };
        _db.PlayHistory.Add(row);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return row.Id;
    }

    public async Task<bool> RecordEndAsync(
        long historyId,
        DateTimeOffset endedAt,
        string? exitReason,
        CancellationToken cancellationToken = default)
    {
        var row = await _db.PlayHistory.FirstOrDefaultAsync(h => h.Id == historyId, cancellationToken).ConfigureAwait(false);
        if (row is null)
        {
            return false;
        }

        row.EndedAt = endedAt;
        row.ExitReason = exitReason;
        var seconds = (int)Math.Max(0, (endedAt - row.StartedAt).TotalSeconds);
        row.DurationSeconds = seconds;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }
}
