using ZamanGames.Application.Diagnostics;

namespace ZamanGames.Application.Emulation;

/// <summary>Which core file a game would be launched with, and why it was chosen.</summary>
public sealed record CoreChoice(DiscoveredCore? Core, string Reason)
{
    /// <summary>Whether a core was found that claims this system.</summary>
    public bool Found => Core is not null;

    public static CoreChoice None(string reason) => new(null, reason);
}

/// <summary>
/// Picks the core a game runs on: the first discovered core whose known systems include the game's
/// system. It answers with a reason when there is none, because "no core for this system" is a fact
/// the screen has to say out loud rather than a launch that silently does nothing.
/// </summary>
public static class CoreResolver
{
    public static CoreChoice ForSystem(CoreDiscoveryReport report, string? systemSlug)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (string.IsNullOrWhiteSpace(systemSlug))
        {
            return CoreChoice.None("the game has no system");
        }

        if (!report.RootExists)
        {
            return CoreChoice.None($"the cores folder does not exist: {report.RootPath}");
        }

        var match = report.Cores.FirstOrDefault(c =>
            c.IsKnown &&
            c.SystemSlugs.Contains(systemSlug, StringComparer.OrdinalIgnoreCase));

        return match is null
            ? CoreChoice.None($"no core for {systemSlug}")
            : new CoreChoice(match, $"core {match.CoreId} for {systemSlug}");
    }
}
