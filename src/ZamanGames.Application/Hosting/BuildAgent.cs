namespace ZamanGames.Application.Hosting;

/// <summary>
/// Whether this process is running on a build service. The distinction matters to the proof gate: a
/// build agent is Windows, but it is not the machine the app ships to, so its evidence must never be
/// counted as the user's own (owner decision 2026-12-12, recorded as KI-03).
/// </summary>
public static class BuildAgent
{
    /// <summary>
    /// The variables a build service sets for itself. A bare `CI=true` is deliberately not one of
    /// them: shells and editors set it too, and a wrong answer here would deny the user's own
    /// machine its proof row.
    /// </summary>
    public static readonly string[] Variables = { "GITHUB_ACTIONS", "GITLAB_CI", "TF_BUILD", "JENKINS_URL" };

    /// <summary>True when one of the build service's own variables is set to anything but false/0.</summary>
    public static bool IsRunningOnBuildAgent(Func<string, string?>? read = null)
    {
        read ??= Environment.GetEnvironmentVariable;

        foreach (var name in Variables)
        {
            var value = read(name);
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
