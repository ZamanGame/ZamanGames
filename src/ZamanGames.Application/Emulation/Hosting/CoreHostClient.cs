using System.Diagnostics;
using System.Globalization;

namespace ZamanGames.Application.Emulation.Hosting;

/// <summary>What the host reported when the core loaded the game.</summary>
public sealed record CoreHostInfo(int Width, int Height, double Fps, double SampleRate);

/// <summary>
/// The app's end of the core host protocol. It starts the host as a separate process, waits for the
/// core to load a game, and reports honestly when the host died: a core that faults takes its own
/// process down and this side keeps running, which is the whole point.
/// </summary>
public sealed class CoreHostClient : IDisposable
{
    private readonly Process _process;

    private CoreHostClient(Process process) => _process = process;

    public CoreHostInfo? Info { get; private set; }

    public string? Error { get; private set; }

    public bool IsRunning => !_process.HasExited;

    public int? ExitCode => _process.HasExited ? _process.ExitCode : null;

    /// <summary>Whether the host ended without a clean stop, which a native fault looks like.</summary>
    public bool Died => _process.HasExited && _process.ExitCode != 0;

    /// <summary>
    /// Starts a host process and waits for its first line. The wait has a limit: a core that hangs
    /// in its own initialisation must not hang the app.
    /// </summary>
    public static CoreHostClient Start(ProcessStartInfo startInfo, TimeSpan? readyTimeout = null)
    {
        ArgumentNullException.ThrowIfNull(startInfo);

        startInfo.RedirectStandardInput = true;
        startInfo.RedirectStandardOutput = true;
        startInfo.RedirectStandardError = true;
        startInfo.UseShellExecute = false;
        startInfo.CreateNoWindow = true;

        var process = Process.Start(startInfo) ?? throw new InvalidOperationException("the core host did not start");
        var client = new CoreHostClient(process);
        client.AwaitReady(readyTimeout ?? TimeSpan.FromSeconds(20));
        return client;
    }

    /// <summary>Runs frames and returns what the core delivered, or null when the host is gone.</summary>
    public (int Frames, int AudioFrames)? Run(int frames)
    {
        if (!Send($"run {frames}"))
        {
            return null;
        }

        // Cores print their own noise on stdout, so only a "frames" line is the answer.
        for (var attempt = 0; attempt < 64; attempt++)
        {
            var line = _process.StandardOutput.ReadLine();
            if (line is null)
            {
                return null;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 3 && parts[0] == "frames" &&
                int.TryParse(parts[1], CultureInfo.InvariantCulture, out var delivered) &&
                int.TryParse(parts[2], CultureInfo.InvariantCulture, out var audio))
            {
                return (delivered, audio);
            }
        }

        return null;
    }

    public void Stop()
    {
        Send("stop");
        if (!_process.WaitForExit(5000))
        {
            try
            {
                _process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
            }
        }
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                Stop();
            }
        }
        catch (InvalidOperationException)
        {
        }

        _process.Dispose();
    }

    /// <summary>
    /// Waits for the first protocol line, skipping anything else. A core prints its own messages on
    /// the same stream - Snes9x writes "Map_LoROMMap" - and treating that as a bad answer would
    /// refuse a core that works.
    /// </summary>
    private void AwaitReady(TimeSpan timeout)
    {
        var deadline = DateTime.UtcNow + timeout;
        for (var attempt = 0; attempt < 256; attempt++)
        {
            var remaining = deadline - DateTime.UtcNow;
            if (remaining <= TimeSpan.Zero)
            {
                Error = "the core did not finish loading in time";
                return;
            }

            var read = _process.StandardOutput.ReadLineAsync();
            if (!read.Wait(remaining))
            {
                Error = "the core did not finish loading in time";
                return;
            }

            var line = read.Result;
            if (line is null)
            {
                Error = "the core host ended before it loaded the game";
                return;
            }

            if (line.StartsWith("error ", StringComparison.Ordinal))
            {
                Error = line["error ".Length..];
                return;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 5 && parts[0] == "ready" &&
                int.TryParse(parts[1], CultureInfo.InvariantCulture, out var width) &&
                int.TryParse(parts[2], CultureInfo.InvariantCulture, out var height) &&
                double.TryParse(parts[3], CultureInfo.InvariantCulture, out var fps) &&
                double.TryParse(parts[4], CultureInfo.InvariantCulture, out var rate))
            {
                Info = new CoreHostInfo(width, height, fps, rate);
                return;
            }
        }

        Error = "the core host kept talking and never said it was ready";
    }

    private bool Send(string line)
    {
        try
        {
            _process.StandardInput.WriteLine(line);
            _process.StandardInput.Flush();
            return true;
        }
        catch (IOException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }
}
