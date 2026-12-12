using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;

namespace ZamanGames.Application.Emulation.Hosting;

/// <summary>
/// The body of the core host: one core in one process, driven by lines on stdin and answered on
/// stdout. It lives in the application assembly so the app binary can run it as a hidden mode,
/// which means the host ships with the app instead of being a second program to find.
/// </summary>
public static class CoreHostRunner
{
    /// <summary>Writes the last frame as a PPM so the picture can be looked at, not guessed at.</summary>
    private static void WritePpm(string path, byte[] bgra, int width, int height)
    {
        using var file = File.Create(path);
        var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
        file.Write(header);
        var rgb = new byte[width * height * 3];
        for (var index = 0; index < width * height; index++)
        {
            rgb[index * 3] = bgra[index * 4 + 2];
            rgb[(index * 3) + 1] = bgra[index * 4 + 1];
            rgb[(index * 3) + 2] = bgra[index * 4];
        }

        file.Write(rgb);
    }

    /// <summary>Run the host. Returns the process exit code.</summary>
    public static int Run(string[] args, TextReader? input = null, TextWriter? output = null)
    {
        ArgumentNullException.ThrowIfNull(args);

        var reader = input ?? Console.In;
        var writer = output ?? Console.Out;

        if (args.Length < 2)
        {
            writer.WriteLine("error usage: --core-host <core> <rom>");
            return 2;
        }

        var corePath = Path.GetFullPath(args[0]);
        var romPath = Path.GetFullPath(args[1]);

        LibretroSession session;
        try
        {
            // The system directory carries the firmware a core needs; the window sets it for this
            // process, and the temp directory stays the fallback when the host is run on its own.
            var systemDirectory = Environment.GetEnvironmentVariable("ZAMAN_SYSTEM_DIR");
            session = LibretroSession.Open(
                corePath,
                string.IsNullOrWhiteSpace(systemDirectory) ? Path.GetTempPath() : systemDirectory,
                "ar",
                new KeyboardInputSource(),
                new AudioOutput());
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or MissingMethodException or IOException)
        {
            writer.WriteLine($"error {ex.GetType().Name}: {ex.Message}");
            writer.Flush();
            return 3;
        }

        try
        {
            CoreOptionDefaults.Apply(session, CoreOptionDefaults.CoreIdFromPath(corePath));

            var started = session.Start(romPath);
            if (!started.Loaded)
            {
                writer.WriteLine($"error {started.Error ?? "the core refused the game"}");
                writer.Flush();
                return 3;
            }

            var av = session.AvInfo;
            writer.WriteLine($"ready {av.BaseWidth} {av.BaseHeight} {av.Fps:0.###} {av.SampleRate:0.###}");
            writer.Flush();

            LibretroFrame? last = null;
            session.FrameReady += frame => last = frame;

            while (reader.ReadLine() is { } line)
            {
                var parts = line.Split(' ', 2, StringSplitOptions.TrimEntries);
                switch (parts[0])
                {
                    case "run" when parts.Length == 2 && int.TryParse(parts[1], out var frames):
                        var run = session.Run(frames);
                        writer.WriteLine($"frames {run.FramesDelivered} {run.AudioFrames}");
                        if (Environment.GetEnvironmentVariable("ZAMAN_TRACE_ENV") == "1")
                        {
                            // Whether the picture actually arrived: a frame of zeroes is a core
                            // that ran but drew nothing, and that is not the same as working.
                            var picture = session.LastFrame;
                            var lit = picture is null ? 0 : picture.Count(b => b != 0);
                            Console.Error.WriteLine($"frame bytes={picture?.Length ?? 0} nonZero={lit}");
                            var dump = Environment.GetEnvironmentVariable("ZAMAN_DUMP_FRAME");
                            if (!string.IsNullOrEmpty(dump) && picture is not null && session.LastWidth > 0)
                            {
                                WritePpm(dump, picture, session.LastWidth, session.LastHeight);
                            }
                        }

                        break;

                    case "stop":
                        writer.WriteLine("bye");
                        writer.Flush();
                        return 0;

                    default:
                        writer.WriteLine("error unknown command");
                        break;
                }

                writer.Flush();
            }

            return 0;
        }
        finally
        {
            session.Dispose();
        }
    }
}
