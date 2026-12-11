namespace ZamanGames.Domain.Entities;

public sealed class GameFavorite
{
    public Guid GameId { get; set; }
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;

    public Game? Game { get; set; }
}

/// <summary>One launch attempt that reached a running engine. Failures are logged in diagnostics.</summary>
public sealed class PlayHistory
{
    public long Id { get; set; }
    public Guid GameId { get; set; }
    public DateTimeOffset StartedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? EndedAt { get; set; }
    public int? DurationSeconds { get; set; }
    public int? CoreRegistryEntryId { get; set; }
    public string? ExitReason { get; set; }

    public Game? Game { get; set; }
    public CoreRegistryEntry? Core { get; set; }
}
