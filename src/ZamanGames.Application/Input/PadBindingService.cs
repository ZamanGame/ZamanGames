using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;

namespace ZamanGames.Application.Input;

public enum BindResult
{
    Bound = 0,
    Unbound = 1,
    ProfileMissing = 2,
    ActionEmpty = 3,
    ButtonAlreadyUsed = 4,
}

/// <summary>
/// Reads and writes the button-to-action map of a controller profile, and captures a press so the user
/// binds a button by pressing it instead of typing a number.
/// </summary>
public sealed class PadBindingService
{
    private readonly ZamanDbContext _db;
    private readonly IPadSource _pad;

    public PadBindingService(ZamanDbContext db, IPadSource pad)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _pad = pad ?? throw new ArgumentNullException(nameof(pad));
    }

    public async Task<IReadOnlyDictionary<string, uint>> ReadAsync(int profileId, CancellationToken cancellationToken = default)
    {
        var profile = await _db.ControllerProfiles.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        return profile is null ? new Dictionary<string, uint>() : Read(profile.MappingJson);
    }

    /// <summary>
    /// Waits for the next button the pad reports and returns it. A capture that is cancelled returns
    /// null rather than a made-up button, so nothing is bound by accident.
    /// </summary>
    public async Task<uint?> CaptureAsync(TimeSpan timeout, CancellationToken cancellationToken = default)
    {
        var completion = new TaskCompletionSource<uint?>(TaskCreationOptions.RunContinuationsAsynchronously);

        void OnPressed(uint button) => completion.TrySetResult(button);

        _pad.ButtonPressed += OnPressed;
        try
        {
            using var timer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timer.CancelAfter(timeout);
            using var registration = timer.Token.Register(() => completion.TrySetResult(null));
            return await completion.Task.ConfigureAwait(false);
        }
        finally
        {
            _pad.ButtonPressed -= OnPressed;
        }
    }

    /// <summary>
    /// Binds an action to the button the user pressed. A button already used by another action is
    /// refused, because two actions on one button is a pad that does two things at once.
    /// </summary>
    public async Task<BindResult> BindAsync(int profileId, string action, uint button, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(action))
        {
            return BindResult.ActionEmpty;
        }

        var profile = await _db.ControllerProfiles
            .FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return BindResult.ProfileMissing;
        }

        var mapping = Read(profile.MappingJson);
        var clash = mapping.FirstOrDefault(pair =>
            pair.Value == button && !string.Equals(pair.Key, action, StringComparison.Ordinal));
        if (!string.IsNullOrEmpty(clash.Key))
        {
            return BindResult.ButtonAlreadyUsed;
        }

        mapping[action] = button;
        profile.MappingJson = JsonSerializer.Serialize(mapping);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return BindResult.Bound;
    }

    public async Task<BindResult> UnbindAsync(int profileId, string action, CancellationToken cancellationToken = default)
    {
        var profile = await _db.ControllerProfiles
            .FirstOrDefaultAsync(p => p.Id == profileId, cancellationToken)
            .ConfigureAwait(false);
        if (profile is null)
        {
            return BindResult.ProfileMissing;
        }

        var mapping = Read(profile.MappingJson);
        if (!mapping.Remove(action))
        {
            return BindResult.Unbound;
        }

        profile.MappingJson = JsonSerializer.Serialize(mapping);
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return BindResult.Unbound;
    }

    /// <summary>The buttons the source has seen since it was created, for the self check line.</summary>
    public PadSelfCheck SelfCheck(IReadOnlyCollection<uint> seen)
    {
        ArgumentNullException.ThrowIfNull(seen);
        return new PadSelfCheck(
            _pad.Api,
            _pad.DeviceName,
            _pad.IsConnected,
            seen.Distinct().Count(),
            _pad.PressedButtons.OrderBy(id => id).ToList());
    }

    private static Dictionary<string, uint> Read(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new Dictionary<string, uint>(StringComparer.Ordinal);
        }

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, uint>>(json)
                   ?? new Dictionary<string, uint>(StringComparer.Ordinal);
        }
        catch (JsonException)
        {
            return new Dictionary<string, uint>(StringComparer.Ordinal);
        }
    }
}
