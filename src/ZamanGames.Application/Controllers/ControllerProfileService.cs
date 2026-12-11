using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Controllers;

/// <summary>Which controller profile applies to a game, and the level it came from.</summary>
public sealed record ControllerProfileChoice(
    ControllerProfile? Profile,
    ControllerProfileScope? Level,
    string Reason)
{
    public bool Found => Profile is not null;

    public static ControllerProfileChoice None(string reason) => new(null, null, reason);
}

/// <summary>
/// Resolves the controller mapping for a game the way the user set it up: a mapping made for that
/// game wins, then one made for its console, then the global one. The level is reported with the
/// profile so a screen can say where a mapping came from instead of silently applying something.
/// </summary>
public sealed class ControllerProfileService
{
    private readonly ZamanDbContext _db;

    public ControllerProfileService(ZamanDbContext db) =>
        _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<ControllerProfileChoice> ResolveAsync(
        Guid gameId,
        int consoleSystemId,
        CancellationToken cancellationToken = default)
    {
        var profiles = await _db.ControllerProfiles
            .AsNoTracking()
            .Where(p =>
                (p.Scope == ControllerProfileScope.Game && p.GameId == gameId) ||
                (p.Scope == ControllerProfileScope.Console && p.ConsoleSystemId == consoleSystemId) ||
                p.Scope == ControllerProfileScope.Global)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var forGame = profiles
            .Where(p => p.Scope == ControllerProfileScope.Game && p.GameId == gameId)
            .OrderByDescending(p => p.Id)
            .FirstOrDefault();
        if (forGame is not null)
        {
            return new ControllerProfileChoice(forGame, ControllerProfileScope.Game, "a mapping made for this game");
        }

        var forConsole = profiles
            .Where(p => p.Scope == ControllerProfileScope.Console && p.ConsoleSystemId == consoleSystemId)
            .OrderByDescending(p => p.Id)
            .FirstOrDefault();
        if (forConsole is not null)
        {
            return new ControllerProfileChoice(forConsole, ControllerProfileScope.Console, "a mapping made for this console");
        }

        var global = profiles
            .Where(p => p.Scope == ControllerProfileScope.Global)
            .OrderByDescending(p => p.IsDefault)
            .ThenByDescending(p => p.Id)
            .FirstOrDefault();

        return global is not null
            ? new ControllerProfileChoice(global, ControllerProfileScope.Global, "the global mapping")
            : ControllerProfileChoice.None("no controller mapping is set up");
    }

    /// <summary>
    /// The mapping as key-to-button pairs, ready for a keyboard or a pad source. A profile whose
    /// JSON cannot be read reports nothing rather than a half-applied mapping.
    /// </summary>
    public static IReadOnlyList<KeyValuePair<string, uint>> ReadMapping(ControllerProfile profile)
    {
        ArgumentNullException.ThrowIfNull(profile);

        if (string.IsNullOrWhiteSpace(profile.MappingJson))
        {
            return Array.Empty<KeyValuePair<string, uint>>();
        }

        try
        {
            var mapping = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, uint>>(profile.MappingJson);
            return mapping is null
                ? Array.Empty<KeyValuePair<string, uint>>()
                : mapping.Select(pair => new KeyValuePair<string, uint>(pair.Key, pair.Value)).ToArray();
        }
        catch (System.Text.Json.JsonException)
        {
            return Array.Empty<KeyValuePair<string, uint>>();
        }
    }
}
