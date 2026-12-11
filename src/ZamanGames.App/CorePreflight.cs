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
    /// <summary>Null when the core loaded and ran a frame; otherwise why it did not.</summary>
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
                return host.Error ?? $"exit {host.ExitCode}";
            }

            host.Run(1);
            host.Stop();
            return host.Died ? $"exit {host.ExitCode}" : null;
        }
        catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
        {
            return ex.Message;
        }
    }
}
