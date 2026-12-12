using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Input;

/// <summary>
/// Keeps the device table in step with the pads that are actually there. One row per device, marked
/// connected while it is readable and left in place with a last-seen time when it goes away, so the
/// history says what was plugged in rather than losing it.
/// </summary>
public sealed class ControllerDeviceRegistry
{
    private readonly ZamanDbContext _db;

    public ControllerDeviceRegistry(ZamanDbContext db) => _db = db ?? throw new ArgumentNullException(nameof(db));

    public async Task<int> SyncAsync(IPadSource pad, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(pad);

        var api = ParseApi(pad.Api);
        var name = string.IsNullOrWhiteSpace(pad.DeviceName) ? "unknown pad" : pad.DeviceName.Trim();
        var row = await _db.ControllerDevices
            .FirstOrDefaultAsync(d => d.Name == name && d.Api == api, cancellationToken)
            .ConfigureAwait(false);

        if (row is null)
        {
            row = new ControllerDevice { Name = name, Api = api };
            _db.ControllerDevices.Add(row);
        }

        row.IsConnected = pad.IsConnected;
        row.LastSeenAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return row.Id;
    }

    private static ControllerApi ParseApi(string api) => api?.Trim().ToLowerInvariant() switch
    {
        "xinput" => ControllerApi.XInput,
        "directinput" => ControllerApi.DirectInput,
        "hid" => ControllerApi.Hid,
        _ => ControllerApi.XInput,
    };
}
