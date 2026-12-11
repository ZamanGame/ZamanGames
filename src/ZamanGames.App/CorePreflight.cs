using System.Diagnostics;
using ZamanGames.Application.Emulation.Hosting;

namespace ZamanGames.App;

/// <summary>
/// Runs a core once in the host process before the app loads it in its own. A core that faults
/// takes that process down and this returns the reason, so the window stays open and the user reads
/// a sentence instead of watching the app disappear.
/// </summary>
internal static class CorePreflight
{
    /// <summary>
    /// Null when the core loaded and ran a frame; otherwise the key of the sentence that says why.
    /// The key, not the host's own English text: an English clause inside an Arabic line reads as a
    /// broken screen, and the host's wording is diagnostics for us, not a sentence for the user.
    /// </summary>
    public static string? Check(string corePath, string gamePath, TimeSpan? timeout = null)
    {
        var executable = Environment.ProcessPath;
        if (string.IsNullOrEmpty(executable))
        {
            return null;
        }

        var startInfo = new ProcessStartInfo(executable);
        startInfo.ArgumentList.Add("--core-host");
        startInfo.ArgumentList.Add(corePath);
        startInfo.ArgumentList.Add(gamePath);

        try
        {
            using var host = CoreHostClient.Start(startInfo, timeout ?? TimeSpan.FromSeconds(20));

            if (host.Info is null)
            {
                host.Stop();
                return ReasonFor(host.Error, host.ExitCode, corePath);
            }

            host.Run(1);
            host.Stop();
            return host.Died ? ReasonFor(null, host.ExitCode, corePath) : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            _ = ex;
            return "preflight.startFailed";
        }
    }

    /// <summary>Cores that draw through the graphics driver instead of into a memory buffer.</summary>
    private static readonly string[] GraphicsCores = { "flycast", "parallel_dc", "swanstation", "beetle_psx_hw", "dolphin" };

    /// <summary>Whether this core is one that needs a graphics context from the frontend.</summary>
    private static bool NeedsGraphics(string corePath)
    {
        var id = ZamanGames.Application.Emulation.CoreOptionDefaults.CoreIdFromPath(corePath);
        return GraphicsCores.Any(name => id.Contains(name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Maps the host's own diagnostic line to the sentence the screen shows.</summary>
    private static string ReasonFor(string? hostError, int? exitCode, string corePath)
    {
        // A core that draws through OpenGL asks the frontend for a context and gets none from this
        // version. Saying so is better than the same sentence every crashed core gets, and it is
        // the truth: RetroArch gave this core a GL context on this machine and it ran.
        if (NeedsGraphics(corePath))
        {
            return "preflight.needsGraphics";
        }

        if (hostError is null)
        {
            return "preflight.died";
        }

        if (hostError.Contains("ended before it loaded", StringComparison.OrdinalIgnoreCase))
        {
            return "preflight.ended";
        }

        if (hostError.Contains("did not finish loading", StringComparison.OrdinalIgnoreCase))
        {
            return "preflight.timeout";
        }

        if (hostError.Contains("refused the game", StringComparison.OrdinalIgnoreCase))
        {
            return "preflight.refused";
        }

        _ = exitCode;
        return "preflight.died";
    }
}
