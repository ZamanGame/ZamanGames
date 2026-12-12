using Microsoft.EntityFrameworkCore;
using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>What one recording pass decided.</summary>
public sealed record VerificationOutcome(
    CoreVerification? Record,
    bool ConsoleBecameSupported,
    string ConsoleSlug,
    string? RefusedReason)
{
    public bool Recorded => Record is not null;
}

/// <summary>
/// Turns a real run into evidence. A game that ran for long enough on a core writes one row naming
/// the game, the core and the frames it delivered, and that row is what moves a console to
/// Supported. A run that was too short is refused with the reason, so the console never claims more
/// than was actually seen.
/// </summary>
public sealed class SystemVerificationService
{
    private readonly ZamanDbContext _db;

    public SystemVerificationService(ZamanDbContext db) => _db = db;

    /// <summary>
    /// Records a run, then promotes the console if this is its first real proof. Returns what it
    /// did, including the reason when it refused to record.
    /// </summary>
    public async Task<VerificationOutcome> RecordRunAsync(
        int consoleSystemId,
        string coreId,
        int framesDelivered,
        double actualFps,
        Guid? gameId = null,
        string gameTitle = "",
        DateTimeOffset? verifiedAtUtc = null,
        CancellationToken cancellationToken = default,
        VerificationEnvironment environment = VerificationEnvironment.WindowsNative)
    {
        var console = await _db.ConsoleSystems
            .FirstOrDefaultAsync(c => c.Id == consoleSystemId, cancellationToken)
            .ConfigureAwait(false);

        if (console is null)
        {
            return new VerificationOutcome(null, false, "", "the console is not in the catalog");
        }

        if (framesDelivered < CoreVerification.MinimumFrames)
        {
            return new VerificationOutcome(
                null,
                false,
                console.Slug,
                $"the run delivered {framesDelivered} frames, and {CoreVerification.MinimumFrames} are needed");
        }

        if (string.IsNullOrWhiteSpace(coreId))
        {
            return new VerificationOutcome(null, false, console.Slug, "the run has no core");
        }

        var record = new CoreVerification
        {
            ConsoleSystemId = consoleSystemId,
            GameId = gameId,
            GameTitle = gameTitle,
            CoreId = coreId,
            FramesDelivered = framesDelivered,
            ActualFps = actualFps,
            VerifiedAtUtc = verifiedAtUtc ?? DateTimeOffset.UtcNow,
            Environment = environment,
            Evidence = $"{gameTitle} on {coreId}, {framesDelivered} frames at {actualFps:0.0} fps{EnvironmentSuffix(environment)}",
        };

        _db.CoreVerifications.Add(record);

        // Only a native Windows run can make a console Supported. Wine runs the same binaries, but
        // the same code has failed on native Windows, so a Wine run proves the core, not the machine
        // the user installs on.
        var becameSupported = false;
        if (environment == VerificationEnvironment.WindowsNative &&
            console.SupportStatus != SupportStatus.Supported)
        {
            console.SupportStatus = SupportStatus.Supported;
            becameSupported = true;
        }

        await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);

        return new VerificationOutcome(record, becameSupported, console.Slug, null);
    }

    /// <summary>The proof rows for one console, newest first.</summary>
    public async Task<IReadOnlyList<CoreVerification>> ListAsync(
        int consoleSystemId,
        CancellationToken cancellationToken = default) =>
        await _db.CoreVerifications
            .Where(v => v.ConsoleSystemId == consoleSystemId)
            .OrderByDescending(v => v.VerifiedAtUtc)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    /// <summary>
    /// Brings every console's status in line with its evidence: Supported when a native Windows run
    /// proves it, and back to InDevelopment when the only rows it has came from Wine or Linux.
    /// Idempotent, and it never invents proof.
    /// </summary>
    public async Task<int> ApplyAsync(CancellationToken cancellationToken = default)
    {
        var verified = await _db.CoreVerifications
            .Where(v => v.Environment == VerificationEnvironment.WindowsNative)
            .Select(v => v.ConsoleSystemId)
            .Distinct()
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

        var consoles = await _db.ConsoleSystems.ToListAsync(cancellationToken).ConfigureAwait(false);
        var changed = 0;

        foreach (var console in consoles)
        {
            if (verified.Contains(console.Id))
            {
                if (console.SupportStatus != SupportStatus.Supported)
                {
                    console.SupportStatus = SupportStatus.Supported;
                    changed++;
                }

                continue;
            }

            if (console.SupportStatus == SupportStatus.Supported)
            {
                console.SupportStatus = SupportStatus.InDevelopment;
                changed++;
            }
        }

        if (changed > 0)
        {
            await _db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }

        return changed;
    }

    private static string EnvironmentSuffix(VerificationEnvironment environment) => environment switch
    {
        VerificationEnvironment.Wine => ", run under Wine, not native Windows",
        VerificationEnvironment.Lab => ", run on Linux, not native Windows",
        VerificationEnvironment.Ci => ", run on a build agent, not the user's machine",
        _ => "",
    };
}
