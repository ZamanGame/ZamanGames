using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

/// <summary>In-game saves and save states are different kinds and never mixed in the UI.</summary>
public sealed class SaveFile
{
    public int Id { get; set; }
    public Guid GameId { get; set; }
    public SaveKind Kind { get; set; }
    public string Path { get; set; } = "";
    public string? Slot { get; set; }
    public long SizeBytes { get; set; }
    public string? Sha256 { get; set; }
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.UtcNow;

    public Game? Game { get; set; }
}
