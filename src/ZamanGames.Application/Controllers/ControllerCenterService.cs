using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Controllers;

public enum DeadZoneResult
{
    Saved = 0,
    OutOfRange = 1,
    NotFound = 2,
}

/// <summary>One mapping row as the controller screen shows it.</summary>
public sealed record ControllerMapRow(
    int Id,
    string Name,
    ControllerProfileScope Scope,
    int ButtonCount,
    double DeadZone,
    bool IsDefault,
    string? DeviceName,
    string? ConsoleName = null,
    string? GameName = null);

/// <summary>A pad the app has seen.</summary>
public sealed record ControllerDeviceRow(
    int Id,
    string Name,
    ControllerApi Api,
    bool IsConnected,
    DateTimeOffset LastSeenAt);

/// <summary>
/// The controller screen's data. Dead zones are stored per profile, which is the level the mapping
/// itself lives at, so a game with a twitchy stick can have its own without touching the rest.
/// </summary>
public sealed class ControllerCenterService
{
    /// <summary>The libretro pad ids every core agrees on, in the order a pad lists them.</summary>
    public static readonly IReadOnlyList<(string Name, uint Id)> StandardButtons = new[]
    {
        ("B", 0u), ("Y", 1u), ("Select", 2u), ("Start", 3u), ("Up", 4u), ("Down", 5u),
        ("Left", 6u), ("Right", 7u), ("A", 8u), ("X", 9u), ("L", 10u), ("R", 11u),
        ("L2", 12u), ("R2", 13u), ("L3", 14u), ("R3", 15u),
    };

    private readonly ZamanDbContext _db;

    public ControllerCenterService(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<IReadOnlyList<ControllerDeviceRow>> DevicesAsync(CancellationToken cancellationToken = default)
    {
        var devices = await _db.ControllerDevices.AsNoTracking()
            .OrderByDescending(d => d.IsConnected)
            .ThenBy(d => d.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return devices
            .Select(d => new ControllerDeviceRow(d.Id, d.Name, d.Api, d.IsConnected, d.LastSeenAt))
            .ToList();
    }

    public async Task<IReadOnlyList<ControllerMapRow>> MapsAsync(CancellationToken cancellationToken = default)
    {
        var profiles = await _db.ControllerProfiles.AsNoTracking()
            .Include(p => p.Device)
            .OrderBy(p => p.Scope)
            .ThenByDescending(p => p.IsDefault)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        // A mapping that belongs to one console or one game says which, by name. "one console" is a
        // category, not an answer to "what does this mapping apply to".
        var consoleIds = profiles.Where(p => p.ConsoleSystemId is not null).Select(p => p.ConsoleSystemId!.Value).Distinct().ToList();
        var gameIds = profiles.Where(p => p.GameId is not null).Select(p => p.GameId!.Value).Distinct().ToList();

        var consoles = await _db.ConsoleSystems.AsNoTracking()
            .Where(c => consoleIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => string.IsNullOrWhiteSpace(c.NameAr) ? c.NameEn : c.NameAr, cancellationToken)
            .ConfigureAwait(false);
        var games = await _db.Games.AsNoTracking()
            .Where(g => gameIds.Contains(g.Id))
            .ToDictionaryAsync(g => g.Id, g => g.Title, cancellationToken)
            .ConfigureAwait(false);

        return profiles
            .Select(p => new ControllerMapRow(
                p.Id,
                p.Name,
                p.Scope,
                ControllerProfileService.ReadMapping(p).Count,
                p.DeadZone,
                p.IsDefault,
                p.Device?.Name,
                p.ConsoleSystemId is not null && consoles.TryGetValue(p.ConsoleSystemId.Value, out var console) ? console : null,
                p.GameId is not null && games.TryGetValue(p.GameId.Value, out var game) ? game : null))
            .ToList();
    }

    public async Task<DeadZoneResult> SetDeadZoneAsync(int profileId, double deadZone, CancellationToken cancellationToken = default)
    {
        // Below 0.05 a drifting stick moves on its own; above 0.40 the outer edge of the stick is gone.
        if (double.IsNaN(deadZone) || deadZone < 0.05 || deadZone > 0.40)
        {
            return DeadZoneResult.OutOfRange;
        }

        var profile = await _db.ControllerProfiles.FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return DeadZoneResult.NotFound;
        }

        profile.DeadZone = Math.Round(deadZone, 2);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return DeadZoneResult.Saved;
    }

    /// <summary>
    /// Writes the standard pad layout as the global mapping when the user has none. It is the layout
    /// every core expects, so a fresh install has a pad that works instead of an empty screen.
    /// </summary>
    public async Task<int> EnsureDefaultMapAsync(CancellationToken cancellationToken = default)
    {
        var existing = await _db.ControllerProfiles
            .FirstOrDefaultAsync(p => p.Scope == ControllerProfileScope.Global && p.IsDefault, cancellationToken)
            .ConfigureAwait(false);
        if (existing is not null)
        {
            return 0;
        }

        var mapping = StandardButtons.ToDictionary(b => b.Name, b => b.Id, StringComparer.Ordinal);
        var profile = new ControllerProfile
        {
            Name = "Standard pad",
            Scope = ControllerProfileScope.Global,
            MappingJson = System.Text.Json.JsonSerializer.Serialize(mapping),
            DeadZone = 0.15,
            IsDefault = true,
        };

        _db.ControllerProfiles.Add(profile);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return 1;
    }
}
