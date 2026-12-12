using ZamanGames.Domain.Enums;

namespace ZamanGames.App;

/// <summary>
/// Which machine this run is really happening on. Wine answers "Windows" to every question the
/// framework asks, so a run inside it would otherwise write the same proof row as a native one.
/// It cannot: the same core has failed on native Windows while working under Wine, and the app is
/// shipped to Windows, so the two have to stay apart in the evidence.
/// </summary>
public static class HostEnvironment
{
    public static VerificationEnvironment Detect()
    {
        if (!OperatingSystem.IsWindows())
        {
            return VerificationEnvironment.Lab;
        }

        try
        {
            using var wineKey = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"Software\Wine");
            if (wineKey is not null)
            {
                return VerificationEnvironment.Wine;
            }
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException)
        {
            // The registry is not readable here; the machine is still a Windows one.
        }

        // A build agent is Windows, but it is not the machine the app ships to. Its proof rows are
        // kept apart so a console can never be called supported on the strength of a build run: the
        // owner's rule is that a console is proved on the user's own machine, and only there.
        if (IsBuildAgent())
        {
            return VerificationEnvironment.Ci;
        }

        return VerificationEnvironment.WindowsNative;
    }

    // Only variables a build service itself sets. A bare CI=true is not enough: shells and editors
    // set it too, and a wrong answer here would deny the user's own machine its proof row.
    private static bool IsBuildAgent()
    {
        foreach (var name in new[] { "GITHUB_ACTIONS", "GITLAB_CI", "TF_BUILD", "JENKINS_URL" })
        {
            var value = Environment.GetEnvironmentVariable(name);
            if (string.IsNullOrEmpty(value))
            {
                continue;
            }

            if (!string.Equals(value, "false", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(value, "0", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
