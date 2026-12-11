using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>Outcome of an edit. <see cref="MessageKey"/> is a localization key, never English prose.</summary>
public sealed record EditOutcome(bool Ok, string MessageKey, string? Value = null)
{
    public static EditOutcome Success(string? value = null) => new(true, "", value);
    public static EditOutcome Failure(string key) => new(false, key);
}

/// <summary>
/// Edits the library records the user owns: the title and the artwork. Artwork is copied into the
/// app's own artwork folder under a content hash, so the library keeps working when the user moves
/// or deletes the picture they picked. Nothing here touches the game file itself.
/// </summary>
public sealed class GameMetadataService
{
    public const int MaxTitleLength = 200;

    public static readonly IReadOnlySet<string> AllowedArtworkExtensions =
        new HashSet<string>(StringComparer.OrdinalIgnoreCase) { ".png", ".jpg", ".jpeg", ".webp", ".bmp" };

    private readonly ZamanDbContext _db;

    public GameMetadataService(ZamanDbContext db) => _db = db;

    /// <summary>Renames a game. Trims the title, refuses an empty one and keeps the row otherwise intact.</summary>
    public async Task<EditOutcome> RenameAsync(Guid gameId, string title, CancellationToken cancellationToken = default)
    {
        var clean = (title ?? "").Trim();
        if (clean.Length == 0)
        {
            return EditOutcome.Failure("library.edit.titleRequired");
        }

        if (clean.Length > MaxTitleLength)
        {
            return EditOutcome.Failure("library.edit.titleTooLong");
        }

        var game = await _db.Games.FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (game is null)
        {
            return EditOutcome.Failure("library.edit.gameNotFound");
        }

        game.Title = clean;
        game.SortTitle = clean.ToUpperInvariant();
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return EditOutcome.Success(clean);
    }

    /// <summary>
    /// Copies an image into <paramref name="artworkRoot"/> and makes it the primary artwork of that
    /// kind. The previous primary of the same kind stays on disk but is no longer primary, so a
    /// failed later save never leaves the game without a cover.
    /// </summary>
    public async Task<EditOutcome> ImportArtworkAsync(
        Guid gameId,
        string sourcePath,
        string artworkRoot,
        ArtworkKind kind = ArtworkKind.Cover,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourcePath) || !File.Exists(sourcePath))
        {
            return EditOutcome.Failure("library.edit.artworkMissing");
        }

        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        if (!AllowedArtworkExtensions.Contains(extension))
        {
            return EditOutcome.Failure("library.edit.artworkFormat");
        }

        var game = await _db.Games
            .Include(g => g.Artwork)
            .FirstOrDefaultAsync(g => g.Id == gameId, cancellationToken)
            .ConfigureAwait(false);
        if (game is null)
        {
            return EditOutcome.Failure("library.edit.gameNotFound");
        }

        var bytes = await File.ReadAllBytesAsync(sourcePath, cancellationToken).ConfigureAwait(false);
        if (bytes.Length == 0)
        {
            return EditOutcome.Failure("library.edit.artworkMissing");
        }

        var folder = Path.Combine(artworkRoot, game.Id.ToString("N"));
        Directory.CreateDirectory(folder);
        var hash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()[..16];
        var destination = Path.Combine(folder, hash + extension);
        if (!File.Exists(destination))
        {
            await File.WriteAllBytesAsync(destination, bytes, cancellationToken).ConfigureAwait(false);
        }

        foreach (var existing in game.Artwork.Where(a => a.Kind == kind && a.IsPrimary))
        {
            existing.IsPrimary = false;
        }

        game.Artwork.Add(new GameArtwork
        {
            GameId = game.Id,
            Kind = kind,
            Path = destination,
            IsPrimary = true,
            Source = "user",
        });

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return EditOutcome.Success(destination);
    }
}
