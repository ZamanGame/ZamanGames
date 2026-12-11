using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;

namespace ZamanGames.Application.Library;

/// <summary>Favorites are a separate table so a library record is never rewritten to mark one.</summary>
public sealed class LibraryFavoritesService
{
    private readonly ZamanDbContext _db;

    public LibraryFavoritesService(ZamanDbContext db) => _db = db;

    /// <summary>Adds the favorite when it is missing and removes it when it is there.</summary>
    /// <returns>The state after the toggle, or null when the game is not in the library.</returns>
    public async Task<bool?> ToggleAsync(Guid gameId, CancellationToken cancellationToken = default)
    {
        var gameExists = await _db.Games.AnyAsync(g => g.Id == gameId, cancellationToken).ConfigureAwait(false);
        if (!gameExists)
        {
            return null;
        }

        var existing = await _db.GameFavorites
            .FirstOrDefaultAsync(f => f.GameId == gameId, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            _db.GameFavorites.Add(new GameFavorite { GameId = gameId });
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return true;
        }

        _db.GameFavorites.Remove(existing);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return false;
    }

    public async Task<HashSet<Guid>> ListAsync(CancellationToken cancellationToken = default) =>
        (await _db.GameFavorites.Select(f => f.GameId).ToListAsync(cancellationToken).ConfigureAwait(false))
        .ToHashSet();
}
