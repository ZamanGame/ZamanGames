using ZamanGames.Domain.Enums;

namespace ZamanGames.Domain.Entities;

/// <summary>A console or computer system. Console order and status are data, never UI constants.</summary>
public sealed class ConsoleSystem
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string Manufacturer { get; set; } = "";
    public int SortOrder { get; set; }
    public SupportStatus SupportStatus { get; set; } = SupportStatus.Planned;

    public ICollection<Game> Games { get; set; } = new List<Game>();
}

public sealed class GameGenre
{
    public int Id { get; set; }
    public string Slug { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string NameAr { get; set; } = "";
}

/// <summary>One game file the user owns. The library record outlives the file (missing-file recovery).</summary>
public sealed class Game
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = "";
    public string? SortTitle { get; set; }
    public int ConsoleSystemId { get; set; }
    public int? GenreId { get; set; }
    public string FilePath { get; set; } = "";
    public string FileFormat { get; set; } = "";
    public long FileSizeBytes { get; set; }
    public string? Region { get; set; }
    public int? ReleaseYear { get; set; }
    public GameStatus Status { get; set; } = GameStatus.Ok;
    public DateTimeOffset AddedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? LastPlayedAt { get; set; }
    public string? Serial { get; set; }

    public ConsoleSystem? ConsoleSystem { get; set; }
    public GameGenre? Genre { get; set; }
    public GameMetadata? Metadata { get; set; }
    public ICollection<GameArtwork> Artwork { get; set; } = new List<GameArtwork>();
}

public sealed class GameMetadata
{
    public Guid GameId { get; set; }
    public string? Description { get; set; }
    public string? Publisher { get; set; }
    public string? Developer { get; set; }
    public string? Rating { get; set; }
    public string? Source { get; set; }
    public DateTimeOffset UpdatedAt { get; set; } = DateTimeOffset.UtcNow;

    public Game? Game { get; set; }
}

public sealed class GameArtwork
{
    public int Id { get; set; }
    public Guid GameId { get; set; }
    public ArtworkKind Kind { get; set; }
    public string Path { get; set; } = "";
    public int? Width { get; set; }
    public int? Height { get; set; }
    public string? Source { get; set; }
    public bool IsPrimary { get; set; }

    public Game? Game { get; set; }
}
