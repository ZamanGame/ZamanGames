using System.Threading;
using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;
using ZamanGames.Infrastructure;

namespace ZamanGames.App;

public partial class App : System.Windows.Application
{
    public static AppServices Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        // A screenshot run renders off-screen. Hardware compositing is what mirrors right-to-left
        // text on the render targets used for checks, so these runs draw in software only.
        if (e.Args.Any(a => a.StartsWith("--screenshot", StringComparison.OrdinalIgnoreCase)))
        {
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        }

        // A crash in a diagnostic run has to leave its reason somewhere readable: the process dies
        // with a bare exit code otherwise, and the runner only shows the last stack line.
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
        {
            if (args.ExceptionObject is Exception ex)
            {
                Console.Error.WriteLine($"unhandled {ex.GetType().FullName}: {ex.Message}");
                Console.Error.WriteLine(ex.StackTrace ?? "");
                try
                {
                    Services?.Logger.LogError(
                        new EventId(1099, "UNHANDLED"),
                        "unhandled {Type}: {Message} at {Top}",
                        ex.GetType().FullName,
                        ex.Message,
                        (ex.StackTrace ?? "").Split('\n').FirstOrDefault() ?? "");
                }
                catch (Exception logFailure) when (logFailure is ObjectDisposedException or InvalidOperationException)
                {
                    // The logger itself is gone; stderr already has the reason.
                }
            }
        };

        base.OnStartup(e);
        OnStartupCore(e);
    }

    private void OnStartupCore(StartupEventArgs e)
    {
        // Hidden mode: this same executable is the core host. One binary ships, and the code that
        // loads a core runs in its own process so a native fault cannot take the window with it.
        if (e.Args.Length > 0 && e.Args[0].Equals("--core-host", StringComparison.OrdinalIgnoreCase))
        {
            ProcessMitigations.WatchForFailFast();
            var hostCoreId = ZamanGames.Application.Emulation.CoreOptionDefaults.CoreIdFromPath(e.Args[1]);
            Console.Error.WriteLine("core-host mitigation: " + ProcessMitigations.RelaxForJit(hostCoreId));
            Console.Error.WriteLine("core-host guards: " + ProcessMitigations.DescribeGuards());
            // Exit rather than Shutdown: the WPF application is not running yet in this mode, and
            // the exit code is what the app side reads to know the core faulted.
            // A Dreamcast core boots a whole BIOS in its emulated CPU and needs more stack than a
            // Windows main thread has, so the host runs on a thread sized for it.
            var exitCode = 0;
            var hostThread = new Thread(
                () => exitCode = ZamanGames.Application.Emulation.Hosting.CoreHostRunner.Run(e.Args[1..]),
                ZamanGames.Application.Emulation.LibretroRunner.CoreStackBytes)
            {
                IsBackground = false,
                Name = "ZamanGames.CoreHost",
            };
            hostThread.Start();
            hostThread.Join();
            Environment.Exit(exitCode);
            return;
        }

        // First paint: only on a normal launch, never in a diagnostic mode that CI runs.
        SplashWindow? splash = null;
        if (e.Args.Length == 0)
        {
            try
            {
                splash = new SplashWindow();
                splash.Show();

                // ZAMAN_SPLASH_HOLD=<milliseconds> holds it on screen for a check that has to
                // photograph it. Diagnostic only: nothing in a normal launch sets it.
                var hold = Environment.GetEnvironmentVariable("ZAMAN_SPLASH_HOLD");
                if (int.TryParse(hold, out var milliseconds) && milliseconds > 0 && milliseconds <= 10000)
                {
                    splash.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
                    Thread.Sleep(milliseconds);
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
            {
                splash = null;
            }
        }

        Services = new AppServices();
        splash?.SayKey("splash.preparing");
        var result = Services.Bootstrap();

        // Diagnostic mode used by CI on real Windows: compose services, create/migrate the
        // database, write a log line, report the result and exit without opening a window.
        if (e.Args.Contains("--self-test", StringComparer.OrdinalIgnoreCase))
        {
            var ok = result.Usable && File.Exists(AppPaths.DatabasePath);
            Services.Logger.LogInformation(
                new EventId(1003, "SELF_TEST"),
                "self-test finished usable={Usable} outcome={Outcome} database={Database}",
                result.Usable, result.Outcome, AppPaths.DatabasePath);
            Shutdown(ok ? 0 : 2);
            return;
        }

        // Diagnostic mode: apply every theme and report the contrast its own colours produce, so the
        // accessibility rule (body text at least 4.5:1 on its surface) is a number and not an opinion.
        var themeIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--theme-report", StringComparison.OrdinalIgnoreCase));
        if (themeIndex >= 0)
        {
            var target = e.Args.Length > themeIndex + 1
                ? e.Args[themeIndex + 1]
                : Path.Combine(Path.GetTempPath(), "theme-report.txt");
            Shutdown(ThemeReport(target));
            return;
        }

        // Diagnostic mode used by CI on real Windows: open the core manager and write it to a PNG,
        // so the screen is looked at on Windows itself rather than under Wine.
        var shotIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-cores", StringComparison.OrdinalIgnoreCase));
        if (shotIndex >= 0 && e.Args.Length > shotIndex + 1)
        {
            var size = e.Args.Length > shotIndex + 2 ? e.Args[shotIndex + 2] : "";
            Shutdown(ScreenshotCores(e.Args[shotIndex + 1], size, page: "cores"));
            return;
        }

        // The console screen gets the same treatment, so its layout is checked the same way.
        var consolesShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-consoles", StringComparison.OrdinalIgnoreCase));
        if (consolesShot >= 0 && e.Args.Length > consolesShot + 1)
        {
            var size = e.Args.Length > consolesShot + 2 ? e.Args[consolesShot + 2] : "";
            Shutdown(ScreenshotCores(e.Args[consolesShot + 1], size, page: "consoles"));
            return;
        }

        var settingsShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-settings", StringComparison.OrdinalIgnoreCase));
        if (settingsShot >= 0 && e.Args.Length > settingsShot + 1)
        {
            Shutdown(ScreenshotCores(
                e.Args[settingsShot + 1],
                e.Args.Length > settingsShot + 2 ? e.Args[settingsShot + 2] : "",
                page: "settings"));
            return;
        }

        var controllerShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-controller", StringComparison.OrdinalIgnoreCase));
        if (controllerShot >= 0 && e.Args.Length > controllerShot + 1)
        {
            Shutdown(ScreenshotCores(
                e.Args[controllerShot + 1],
                e.Args.Length > controllerShot + 2 ? e.Args[controllerShot + 2] : "",
                page: "controller"));
            return;
        }

        var downloadsShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-downloads", StringComparison.OrdinalIgnoreCase));
        if (downloadsShot >= 0 && e.Args.Length > downloadsShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[downloadsShot + 1], e.Args.Length > downloadsShot + 2 ? e.Args[downloadsShot + 2] : "", page: "downloads"));
            return;
        }

        var emuShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-emulators", StringComparison.OrdinalIgnoreCase));
        if (emuShot >= 0 && e.Args.Length > emuShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[emuShot + 1], e.Args.Length > emuShot + 2 ? e.Args[emuShot + 2] : "", page: "emulators"));
            return;
        }

        var splashShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-splash", StringComparison.OrdinalIgnoreCase));
        if (splashShot >= 0 && e.Args.Length > splashShot + 1)
        {
            Shutdown(ScreenshotSplash(e.Args[splashShot + 1]));
            return;
        }

        var savesShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-saves", StringComparison.OrdinalIgnoreCase));
        if (savesShot >= 0 && e.Args.Length > savesShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[savesShot + 1], e.Args.Length > savesShot + 2 ? e.Args[savesShot + 2] : "", page: "saves"));
            return;
        }

        var aboutShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-about", StringComparison.OrdinalIgnoreCase));
        if (aboutShot >= 0 && e.Args.Length > aboutShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[aboutShot + 1], e.Args.Length > aboutShot + 2 ? e.Args[aboutShot + 2] : "", page: "about"));
            return;
        }

        var favoritesShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-favorites", StringComparison.OrdinalIgnoreCase));
        if (favoritesShot >= 0 && e.Args.Length > favoritesShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[favoritesShot + 1], e.Args.Length > favoritesShot + 2 ? e.Args[favoritesShot + 2] : "", page: "favorites"));
            return;
        }

        var recentShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-recent", StringComparison.OrdinalIgnoreCase));
        if (recentShot >= 0 && e.Args.Length > recentShot + 1)
        {
            Shutdown(ScreenshotCores(e.Args[recentShot + 1], e.Args.Length > recentShot + 2 ? e.Args[recentShot + 2] : "", page: "recent"));
            return;
        }

        var libraryShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-library", StringComparison.OrdinalIgnoreCase));
        if (libraryShot >= 0 && e.Args.Length > libraryShot + 1)
        {
            var size = e.Args.Length > libraryShot + 2 ? e.Args[libraryShot + 2] : "";
            Shutdown(ScreenshotCores(e.Args[libraryShot + 1], size, page: "library"));
            return;
        }

        // A picture of the window itself in a named theme, so a claim about themes on a public page
        // has a picture behind it rather than a list in a JSON file.
        var homeShot = Array.FindIndex(e.Args, a => string.Equals(a, "--screenshot-home", StringComparison.OrdinalIgnoreCase));
        if (homeShot >= 0 && e.Args.Length > homeShot + 1)
        {
            var themeId = e.Args.Length > homeShot + 2 ? e.Args[homeShot + 2] : string.Empty;
            RunScreenshotHome(e.Args[homeShot + 1], themeId);
            return;
        }

        // The library takes a folder through a dialog; CI has no dialog. This runs the same scan and
        // the same import the button runs, so a recorded session can play a real game instead of an
        // empty library, and the file it adds is deleted again by the run's own cleanup step.
        var addIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--add-games", StringComparison.OrdinalIgnoreCase));
        if (addIndex >= 0 && e.Args.Length > addIndex + 1)
        {
            Shutdown(AddGamesFolder(e.Args[addIndex + 1]));
            return;
        }

        // CI recording: the window is walked through its own screens and then plays a real game while
        // the window itself is written to PNG frames. A screen recorder on the runner has no desktop
        // to grab, and gdigrab came back empty; the window's own pixels are the honest source, and the
        // clip is assembled from them. The frames are the product, not a picture of it.
        var tourIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--tour-frames", StringComparison.OrdinalIgnoreCase));
        if (tourIndex >= 0 && e.Args.Length > tourIndex + 1)
        {
            var playSeconds = e.Args.Length > tourIndex + 2 && int.TryParse(e.Args[tourIndex + 2], out var parsedSeconds)
                ? parsedSeconds
                : 6;
            RunTourFrames(e.Args[tourIndex + 1], playSeconds);
            return;
        }

        // Diagnostic mode used by CI on real Windows: play a real game through the app's own
        // composition (keyboard, waveOut sink, paced run loop) for a few seconds, report the
        // numbers in the log and exit without opening a window.
        var demoIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase));
        if (demoIndex >= 0)
        {
            RunDemo();
            return;
        }

        var playIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--play-test", StringComparison.OrdinalIgnoreCase));
        if (playIndex >= 0 && e.Args.Length > playIndex + 2)
        {
            Shutdown(RunPlayTest(e.Args[playIndex + 1], e.Args[playIndex + 2]));
            return;
        }

        // Verification mode used by CI on real Windows: run a real game on a real core through the
        // same session the window uses, then write the proof row from that run. It is the same gate
        // the window applies when a session stops, so a console can only reach Supported from a run
        // that actually happened.
        var clickIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--click-core-download", StringComparison.OrdinalIgnoreCase));
        if (clickIndex >= 0 && e.Args.Length > clickIndex + 1)
        {
            // The click has to run on the UI thread's own loop: blocking it with GetResult would
            // deadlock the awaits inside the screen. The continuation shuts the app down.
            RunClickCoreDownload(e.Args[clickIndex + 1]);
            return;
        }

        var downloadIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--download-core", StringComparison.OrdinalIgnoreCase));
        if (downloadIndex >= 0 && e.Args.Length > downloadIndex + 1)
        {
            Shutdown(RunCoreDownload(e.Args[downloadIndex + 1]));
            return;
        }

        var inputProofIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--input-proof", StringComparison.OrdinalIgnoreCase));
        if (inputProofIndex >= 0 && e.Args.Length > inputProofIndex + 3)
        {
            Shutdown(RunInputProof(
                e.Args[inputProofIndex + 1],
                e.Args[inputProofIndex + 2],
                int.TryParse(e.Args[inputProofIndex + 3], out var proofFrames) ? proofFrames : 60));
            return;
        }

        var verifyIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--verify-core", StringComparison.OrdinalIgnoreCase));
        if (verifyIndex >= 0)
        {
            ProcessMitigations.WatchForFailFast();
            var verifyCoreId = verifyIndex + 1 < e.Args.Length
                ? ZamanGames.Application.Emulation.CoreOptionDefaults.CoreIdFromPath(e.Args[verifyIndex + 1])
                : null;
            var mitigation = ProcessMitigations.RelaxForJit(verifyCoreId);
            var guards = ProcessMitigations.DescribeGuards();
            Console.Error.WriteLine("verify-core mitigation: " + mitigation);
            Console.Error.WriteLine("verify-core guards: " + guards);
            try
            {
                Services.Logger.LogInformation(
                    new EventId(1106, "MITIGATION"),
                    "verify-core mitigation={Mitigation} applied={Applied} guards={Guards}",
                    mitigation,
                    ProcessMitigations.Applied,
                    guards);
            }
            catch (InvalidOperationException)
            {
                // The logger is not up yet; stderr already has the answer.
            }
        }

        if (verifyIndex >= 0 && e.Args.Length > verifyIndex + 5)
        {
            var verify = RunVerifyCore(
                e.Args[verifyIndex + 1],
                e.Args[verifyIndex + 2],
                int.TryParse(e.Args[verifyIndex + 3], out var frameCount) ? frameCount : 0,
                e.Args[verifyIndex + 4],
                e.Args[verifyIndex + 5]);
            Shutdown(verify);
            return;
        }

        if (!result.Usable)
        {
            MessageBox.Show(
                $"تعذر تجهيز قاعدة البيانات: {result.ErrorCode}\n{result.Detail}",
                "ألعاب زمان",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
            return;
        }

        ShowFirstRunIfNeeded();
        splash?.SayKey("splash.library");
        new MainWindow().Show();
        splash?.Close();
    }

    /// <summary>
    /// Runs a game on a real core and writes the proof row for the console it belongs to. A run that
    /// delivers too few frames, or no picture at all, records nothing and exits non-zero: the gate is
    /// the row, and the row is only written from a run that happened.
    /// </summary>
    /// <summary>
    /// Proves a button pressed on the pad reaches the core, by reading the core's own memory. Two runs
    /// of the same game for the same number of frames: one with nothing pressed, one with a button
    /// held. If the memory differs, the core received the press - the number comes from inside the
    /// core, not from our own state.
    /// </summary>
    /// <summary>
    /// Shows the window, presses the download button for a missing core with the mouse, and prints
    /// what the button's rectangle was and what the queue did. Exits 0 only if the queue started.
    /// </summary>
    private static void RunClickCoreDownload(string coreSlug)
    {
        var window = new MainWindow();
        window.Loaded += async (_, _) =>
        {
            var facts = await window.ClickCoreDownloadAsync(coreSlug);
            Console.WriteLine(facts);

            // The queue started if the item it reports is queued, running or done. Looking for
            // "found=True" here was wrong: that word is on the first line, not in this result line.
            var started = facts.Contains("state=Queued", StringComparison.Ordinal) ||
                          facts.Contains("state=Running", StringComparison.Ordinal) ||
                          facts.Contains("state=Done", StringComparison.Ordinal);

            window.Close();
            Current.Shutdown(started ? 0 : 8);
        };
        window.Show();
    }

    /// <summary>
    /// Downloads one core through the queue the app uses, installs it, and prints what happened. The
    /// point is to exercise the real path over the real network: enqueue, progress, unpack, install.
    /// </summary>
    private static int RunCoreDownload(string coreSlug)
    {
        var queue = new ZamanGames.Application.Downloads.DownloadQueue(
            Path.Combine(AppPaths.DataRoot, "downloads"));
        var service = new ZamanGames.Application.Downloads.CoreDownloadService(queue, AppPaths.CoresRoot);
        using var coordinator = new ZamanGames.Application.Downloads.CoreDownloadCoordinator(queue, service);

        var finished = new System.Threading.Tasks.TaskCompletionSource<ZamanGames.Application.Downloads.CoreDownloadEvent>(
            System.Threading.Tasks.TaskCreationOptions.RunContinuationsAsynchronously);
        coordinator.Finished += result => finished.TrySetResult(result);

        var item = coordinator.Enqueue(coreSlug);
        if (!finished.Task.Wait(TimeSpan.FromMinutes(3)))
        {
            Console.WriteLine($"coreDownload: slug={coreSlug} state=timeout bytes={item.BytesReceived}");
            queue.Dispose();
            return 7;
        }

        var outcome = finished.Task.Result;
        Console.WriteLine(
            $"coreDownload: slug={outcome.CoreSlug} state={outcome.State} bytes={item.BytesReceived} " +
            $"path={outcome.CorePath ?? "-"} detail={outcome.Detail ?? "-"}");

        queue.Dispose();
        return outcome.State == ZamanGames.Application.Downloads.DownloadState.Done ? 0 : 6;
    }

    private static int RunInputProof(string corePath, string gamePath, int frames)
    {
        if (frames <= 0)
        {
            Console.Error.WriteLine("input-proof: frames must be above zero");
            return 4;
        }

        static string Fingerprint(byte[] ram)
        {
            if (ram.Length == 0)
            {
                return "none";
            }

            var hash = System.Security.Cryptography.SHA256.HashData(ram);
            return Convert.ToHexString(hash, 0, 8).ToLowerInvariant();
        }

        byte[] Run(bool press, out long polls, out int ramSize)
        {
            var pad = new ZamanGames.Application.Input.FakePadSource("xinput", "input proof pad");
            var input = new ZamanGames.Application.Emulation.Input.CombinedInputSource(
                new ZamanGames.Application.Emulation.Input.KeyboardInputSource(),
                new ZamanGames.Application.Emulation.Input.PadInputSource(pad));

            using var audio = new AudioOutput();
            using var session = LibretroSession.Open(corePath, AppPaths.SystemRoot, "ar", input, audio);
            CoreOptionDefaults.Apply(session, CoreOptionDefaults.CoreIdFromPath(corePath));
            var started = session.Start(gamePath);
            if (!started.Loaded)
            {
                Console.Error.WriteLine("input-proof: the core could not load the game: " + started.Error);
                polls = 0;
                ramSize = 0;
                return Array.Empty<byte>();
            }

            // A sequence rather than one held button: a game that ignores Start may still react to a
            // direction, and a menu that needs a press then a release gets both.
            if (press)
            {
                var third = Math.Max(1, frames / 3);
                foreach (var button in new[]
                         {
                             ZamanGames.Application.Emulation.Input.RetroJoypadId.Start,
                             ZamanGames.Application.Emulation.Input.RetroJoypadId.A,
                             ZamanGames.Application.Emulation.Input.RetroJoypadId.Down,
                         })
                {
                    pad.Press(button);
                    session.Run(third);
                    pad.Release(button);
                }

                var rest = frames - (third * 3);
                if (rest > 0)
                {
                    session.Run(rest);
                }
            }
            else
            {
                session.Run(frames);
            }
            polls = session.InputPolls;
            ramSize = session.SystemRamSize;
            return session.ReadSystemRam();
        }

        var quiet = Run(press: false, out var quietPolls, out var quietRamSize);
        var pressed = Run(press: true, out var pressedPolls, out var pressedRamSize);

        if (quiet.Length == 0 || pressed.Length == 0)
        {
            Console.WriteLine(
                $"inputProof: ram=none quietRam={quietRamSize} pressedRam={pressedRamSize} " +
                $"polls={quietPolls}/{pressedPolls} differ=False");
            return 5;
        }

        var differs = !quiet.AsSpan().SequenceEqual(pressed);
        var changedBytes = 0;
        for (var i = 0; i < Math.Min(quiet.Length, pressed.Length); i++)
        {
            if (quiet[i] != pressed[i])
            {
                changedBytes++;
            }
        }

        Console.WriteLine(
            $"inputProof: frames={frames} ram={quiet.Length} quiet={Fingerprint(quiet)} pressed={Fingerprint(pressed)} " +
            $"changedBytes={changedBytes} polls={quietPolls}/{pressedPolls} differ={(differs ? "True" : "False")}");
        return differs ? 0 : 6;
    }

    private static int RunVerifyCore(string corePath, string gamePath, int frames, string consoleSlug, string gameTitle)
    {
        if (frames <= 0)
        {
            Services.Logger.LogError(new EventId(1007, "VERIFY_CORE_BAD_ARGS"), "verify-core needs a frame count above zero");
            return 4;
        }

        // The core's own words, in the app log: a refusal usually comes with a reason that only the
        // core knows, and this mode has no window to show it in.
        ZamanGames.Application.Emulation.LibretroEnvironment.CoreLog = (level, text) =>
            Services.Logger.LogInformation(new EventId(1012, "CORE_LOG"), "core log {Level}: {Text}", level, text);

        var input = new KeyboardInputSource();
        input.Press("START");
        using var audio = new AudioOutput();
        using var session = LibretroSession.Open(corePath, AppPaths.SystemRoot, "ar", input, audio);

        CoreOptionDefaults.Apply(session, CoreOptionDefaults.CoreIdFromPath(corePath));

        // Which graphics context the core was given, in one line: a machine with no usable OpenGL
        // says so here instead of leaving a core's refusal unexplained.
        Services.Logger.LogInformation(
            new EventId(1011, "VERIFY_CORE_GRAPHICS"),
            "verify-core graphics={Graphics}",
            session.Graphics?.Diagnostics() ?? ("none: " + ZamanGames.Application.Emulation.Hosting.GlContext.CreationError));

        var started = session.Start(gamePath);
        if (!started.Loaded)
        {
            Services.Logger.LogError(
                new EventId(1008, "VERIFY_CORE_FAILED"),
                "verify-core could not load the game: {Error}",
                started.Error);
            return 3;
        }

        var rate = (int)Math.Max(1, Math.Round(session.AvInfo.SampleRate));
        var audioOpen = audio.Start(new ZamanGames.App.Audio.WaveOutAudioSink(), rate);
        var fps = session.AvInfo.Fps > 1 ? session.AvInfo.Fps : 60;

        using var runner = new LibretroRunner(() => session.Run(1), fps);
        runner.Start();
        var deadline = DateTime.UtcNow.AddSeconds(45);
        var reported = "";
        while (runner.Stats.Frames < frames && runner.Stats.Error is null && DateTime.UtcNow < deadline)
        {
            // A core that dies takes the process with it, so the questions it was refused are logged
            // while it runs: after a fail-fast there is nothing left to log them from.
            var declined = string.Join(",", session.DeclinedCommands);
            if (declined != reported)
            {
                reported = declined;
                Services.Logger.LogInformation(
                    new EventId(1013, "VERIFY_CORE_DECLINED"),
                    "verify-core declined={Declined} frames={Frames}",
                    declined.Length == 0 ? "-" : declined,
                    runner.Stats.Frames);
            }

            Thread.Sleep(100);
        }

        runner.Stop();
        var stats = runner.Stats;
        audio.Stop();

        var picture = session.LastFrame;
        var lit = picture is null ? 0 : picture.Count(b => b != 0);
        var consoleId = 0;
        using (var db = new ZamanGames.Database.ZamanDbContext(
                   new DbContextOptionsBuilder<ZamanGames.Database.ZamanDbContext>()
                       .UseSqlite($"Data Source={AppPaths.DatabasePath}")
                       .Options))
        {
            var console = db.ConsoleSystems.FirstOrDefault(c => c.Slug == consoleSlug);
            if (console is null)
            {
                Services.Logger.LogError(
                    new EventId(1009, "VERIFY_CORE_NO_CONSOLE"),
                    "verify-core found no console with slug {Slug}",
                    consoleSlug);
                return 5;
            }

            consoleId = console.Id;
            var verification = new ZamanGames.Application.Library.SystemVerificationService(db);
            var outcome = verification.RecordRunAsync(
                    console.Id,
                    CoreOptionDefaults.CoreIdFromPath(corePath),
                    (int)stats.Frames,
                    stats.ActualFps,
                    null,
                    gameTitle,
                    environment: HostEnvironment.Detect())
                .GetAwaiter()
                .GetResult();

            Services.Logger.LogInformation(
                new EventId(1010, "VERIFY_CORE"),
                "verify-core finished frames={Frames} rate={Rate} target={Target} audioOpen={AudioOpen} litBytes={Lit} pictureBytes={PictureBytes} console={Console} recorded={Recorded} refused={Refused} becameSupported={BecameSupported} declined={Declined} envError={EnvError} error={Error}",
                stats.Frames,
                Math.Round(stats.ActualFps, 1),
                Math.Round(fps, 2),
                audioOpen,
                lit,
                picture?.Length ?? 0,
                outcome.ConsoleSlug,
                outcome.Recorded,
                outcome.RefusedReason ?? "-",
                outcome.ConsoleBecameSupported,
                string.Join(",", session.DeclinedCommands),
                session.EnvironmentError ?? "-",
                stats.Error ?? "-");

            if (!outcome.Recorded || lit == 0)
            {
                return 6;
            }
        }

        _ = consoleId;
        return 0;
    }

    /// <summary>
    /// Plays a game for three seconds through the same pieces the window uses: the keyboard source,
    /// the waveOut sink, the session and the paced run loop. It returns 0 only when frames were
    /// really produced, so a machine without a sound device still passes (the panel would say so)
    /// while a core that never ran does not.
    /// </summary>
    /// <summary>
    /// Walks the real window through three screens at a walking pace, so a screen recording shows the
    /// program being used rather than a still picture of it. The window closes itself at the end.
    /// </summary>
    private static void RunDemo()
    {
        var window = new MainWindow
        {
            Width = 1400,
            Height = 820,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 40,
            Top = 40,
        };

        window.Loaded += async (_, _) =>
        {
            var pace = TimeSpan.FromMilliseconds(4200);
            await window.ShowLibraryForScreenshotAsync();
            await Task.Delay(pace);
            await window.ShowConsolesForScreenshotAsync();
            await Task.Delay(pace);
            await window.ShowCoresForScreenshotAsync();
            await Task.Delay(pace);
            window.Close();
            Current.Shutdown(0);
        };

        window.Show();
    }

    private static int RunPlayTest(string corePath, string gamePath)
    {
        var input = new KeyboardInputSource();
        input.Press("X");
        using var audio = new AudioOutput();
        using var session = LibretroSession.Open(corePath, AppPaths.SystemRoot, "ar", input, audio);

        var started = session.Start(gamePath);
        if (!started.Loaded)
        {
            Services.Logger.LogError(
                new EventId(1005, "PLAY_TEST_FAILED"),
                "play-test could not load the game: {Error}",
                started.Error);
            return 3;
        }

        var rate = (int)Math.Max(1, Math.Round(session.AvInfo.SampleRate));
        var audioOpen = audio.Start(new ZamanGames.App.Audio.WaveOutAudioSink(), rate);
        var fps = session.AvInfo.Fps > 1 ? session.AvInfo.Fps : 60;

        using var runner = new LibretroRunner(() => session.Run(1), fps);
        runner.Start();
        Thread.Sleep(3000);
        runner.Stop();

        var stats = runner.Stats;
        var sound = audio.Stats;
        audio.Stop();

        // Saves are part of the play path too: a state must be produced, and a battery save must be
        // reported with its real size (a cartridge without a battery honestly reports 0).
        var state = session.SaveState();
        var battery = session.ReadSaveRam();

        Services.Logger.LogInformation(
            new EventId(1004, "PLAY_TEST"),
            "play-test finished frames={Frames} rate={Rate} target={Target} audioOpen={AudioOpen} audioPlayed={Played} audioDropped={Dropped} audioError={AudioError} stateBytes={StateBytes} saveRamBytes={SaveRamBytes}",
            stats.Frames,
            Math.Round(stats.ActualFps, 1),
            Math.Round(fps, 2),
            audioOpen,
            sound.FramesPlayed,
            sound.FramesDropped,
            sound.Error ?? "-",
            state?.Length ?? 0,
            battery.Length);

        return stats.Frames > 60 && state is { Length: > 0 } ? 0 : 4;
    }

    private static void ShowFirstRunIfNeeded()
    {
        var settings = Services.GetRequiredService<SettingsStore>();
        var completed = settings.GetAsync("firstrun.completed").GetAwaiter().GetResult();
        if (string.Equals(completed, "true", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var themes = new Theming.ThemeService(Current.Resources);
        var wizard = new FirstRunWindow(themes);
        wizard.ShowDialog();

        if (!wizard.Completed)
        {
            // Closed without finishing: keep the defaults and ask again on the next launch.
            return;
        }

        settings.SetLanguageAsync(wizard.SelectedLanguage).GetAwaiter().GetResult();
        settings.SetThemeAsync(wizard.SelectedThemeId).GetAwaiter().GetResult();
        settings.SetAsync("firstrun.gamesRoot", wizard.GamesRootPath).GetAwaiter().GetResult();

        // The folder chosen in the wizard is the first storage root, so the storage screen and
        // the library agree about where games live from the very first launch.
        if (!string.IsNullOrWhiteSpace(wizard.GamesRootPath))
        {
            var db = Services.GetRequiredService<ZamanGames.Database.ZamanDbContext>();
            new ZamanGames.Application.Storage.StorageLocationService(db)
                .AddAsync(wizard.GamesRootPath)
                .GetAwaiter()
                .GetResult();
        }

        settings.SetAsync("firstrun.completed", "true").GetAwaiter().GetResult();
        Services.Logger.LogInformation(new EventId(1004, "FIRST_RUN_COMPLETED"), "first run completed");
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Services?.Dispose();
        base.OnExit(e);
    }

    /// <summary>Opens the core manager, waits for it to lay out, writes it to a PNG and exits.</summary>
    /// <summary>
    /// Every theme, applied in turn, with the contrast ratio its own brushes give for body text on the
    /// window background and on a card surface. 4.5:1 is the rule the design system sets.
    /// </summary>
    private static int ThemeReport(string path)
    {
        try
        {
            // A GUI subsystem binary has no stdout anyone can read, so the report is a file first.
            using var writer = new StreamWriter(path, append: false);
            var themes = new ZamanGames.App.Theming.ThemeService(Current.Resources);
            var resources = Current.Resources;
            var problems = 0;

            foreach (var theme in themes.Themes)
            {
                themes.Apply(theme.Id);

                var background = ColorOf(resources, "BackgroundBrush");
                var surface = ColorOf(resources, "SurfaceBrush");
                var text = ColorOf(resources, "TextPrimaryBrush");
                var secondary = ColorOf(resources, "TextSecondaryBrush");

                var onBackground = Contrast(text, background);
                var onSurface = Contrast(text, surface);
                // Secondary text is drawn with alpha over the surface, so the colour that matters is
                // the one the eye sees, not the raw ARGB value.
                var secondaryOnSurface = Contrast(Composite(secondary, surface), surface);
                if (onBackground < 4.5 || onSurface < 4.5)
                {
                    problems++;
                }

                writer.WriteLine(
                    $"theme {theme.Id}: text/background={onBackground:0.00}:1 text/surface={onSurface:0.00}:1 " +
                    $"secondary/surface={secondaryOnSurface:0.00}:1 passes={(onBackground >= 4.5 && onSurface >= 4.5)}");
            }

            writer.WriteLine($"theme report: themes={themes.Themes.Count} belowTheRule={problems} file={path}");
            writer.Flush();
            return problems == 0 ? 0 : 4;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"theme-report failed: {ex.GetType().Name}: {ex.Message}");
            return 7;
        }
    }

    private static System.Windows.Media.Color ColorOf(ResourceDictionary resources, string key) =>
        resources[key] is System.Windows.Media.SolidColorBrush brush
            ? brush.Color
            : throw new InvalidOperationException($"resource {key} is not a solid colour brush");

    /// <summary>Puts a translucent colour over an opaque one, which is what the screen really shows.</summary>
    private static System.Windows.Media.Color Composite(
        System.Windows.Media.Color top,
        System.Windows.Media.Color bottom)
    {
        var alpha = top.A / 255.0;
        byte Mix(byte t, byte b) => (byte)Math.Round((t * alpha) + (b * (1 - alpha)));

        return System.Windows.Media.Color.FromRgb(Mix(top.R, bottom.R), Mix(top.G, bottom.G), Mix(top.B, bottom.B));
    }

    /// <summary>WCAG relative luminance and contrast ratio, on the colours the theme actually ships.</summary>
    private static double Contrast(System.Windows.Media.Color a, System.Windows.Media.Color b)
    {
        var la = Luminance(a);
        var lb = Luminance(b);
        var light = Math.Max(la, lb);
        var dark = Math.Min(la, lb);
        return (light + 0.05) / (dark + 0.05);
    }

    private static double Luminance(System.Windows.Media.Color color)
    {
        static double Channel(byte value)
        {
            var c = value / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return (0.2126 * Channel(color.R)) + (0.7152 * Channel(color.G)) + (0.0722 * Channel(color.B));
    }

    /// <summary>
    /// Renders a laid-out element to a PNG. Text goes through a VisualBrush on a DrawingVisual rather
    /// than RenderTargetBitmap.Render(element) directly: the direct path mirrors right-to-left text on
    /// the render targets this app is checked on, which turned every screenshot into a geometry-only
    /// artefact. The bitmap is then inspected the way a reader would see it.
    /// </summary>
    /// <summary>
    /// Runs the queued dispatcher work without leaving this method. Awaiting a dispatcher round-trip
    /// from a caller that blocks the UI thread deadlocks, and that hung a CI job twice: once for
    /// fifteen minutes and once for the job's own timeout.
    /// </summary>
    private static void PumpDispatcher()
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.ApplicationIdle,
            new Action(() => frame.Continue = false));
        System.Windows.Threading.Dispatcher.PushFrame(frame);
    }

    private static void RenderElementToPng(System.Windows.FrameworkElement root, string path)
    {
        var width = (int)Math.Max(1, root.ActualWidth);
        var height = (int)Math.Max(1, root.ActualHeight);

        // The off-screen path mirrors the tree horizontally for right-to-left content - the live
        // window is correct, the bitmap is not - so the brush is drawn through a flip that puts the
        // picture back the way the screen shows it. MirrorStatus() checks the result and the facts
        // line carries the verdict, so a future runtime that stops mirroring is caught, not assumed.
        var brush = new System.Windows.Media.VisualBrush(root) { Stretch = System.Windows.Media.Stretch.None };
        brush.RelativeTransform = new System.Windows.Media.ScaleTransform(-1, 1, 0.5, 0.5);

        var visual = new System.Windows.Media.DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(brush, null, new System.Windows.Rect(0, 0, width, height));
        }

        var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(
            width, height, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        bitmap.Render(visual);

        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    /// <summary>
    /// Measures the dead-zone slider from the rendered pixels: how wide the track is, how much of it
    /// is filled, and where the thumb sits. The control's own properties can say one thing while the
    /// picture says another, so the numbers that matter are read from the picture.
    /// </summary>
    private static string MeasureSliderPixels(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var decoder = System.Windows.Media.Imaging.PngBitmapDecoder.Create(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var converted = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                decoder.Frames[0], System.Windows.Media.PixelFormats.Bgra32, null, 0);

            var width = converted.PixelWidth;
            var height = converted.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            converted.CopyPixels(pixels, stride, 0);

            static bool Accent(byte b, byte g, byte r) => r > 200 && g is > 80 and < 170 && b < 90;
            static bool Bright(byte b, byte g, byte r) => r > 225 && g > 225 && b > 225;

            // The row is chosen by its longest unbroken run of accent colour, not by its total accent
            // count: orange text elsewhere on the screen has more pixels in a row than a thin bar.
            var bestRow = -1;
            var bestCount = 0;
            var bestStart = 0;
            var bestEnd = 0;
            for (var y = height / 3; y < height; y++)
            {
                var runStart = -1;
                for (var x = 0; x < width; x++)
                {
                    var index = (y * stride) + (x * 4);
                    var accent = Accent(pixels[index], pixels[index + 1], pixels[index + 2]);
                    if (accent && runStart < 0)
                    {
                        runStart = x;
                    }
                    else if (!accent && runStart >= 0)
                    {
                        var runLength = x - runStart;
                        if (runLength > bestCount)
                        {
                            bestCount = runLength;
                            bestRow = y;
                            bestStart = runStart;
                            bestEnd = x - 1;
                        }

                        runStart = -1;
                    }
                }

                if (runStart >= 0 && width - runStart > bestCount)
                {
                    bestCount = width - runStart;
                    bestRow = y;
                    bestStart = runStart;
                    bestEnd = width - 1;
                }
            }

            if (bestRow < 0 || bestCount < 20)
            {
                return "sliderPixels=none";
            }

            // A rounded bar is anti-aliased at its top and bottom rows, where the neighbouring pixels
            // are neither track nor background. The measurement is taken from the widest row near the
            // accent run instead of from one arbitrary row.
            var widest = 0;
            var chosenRow = bestRow;
            var chosenLeft = bestStart;
            var chosenRight = bestEnd;
            for (var candidate = Math.Max(0, bestRow - 3); candidate <= Math.Min(height - 1, bestRow + 3); candidate++)
            {
                var (candidateLeft, candidateRight) = WalkTrack(pixels, stride, width, candidate, bestStart, bestEnd);
                if (candidateRight - candidateLeft > widest)
                {
                    widest = candidateRight - candidateLeft;
                    chosenRow = candidate;
                    chosenLeft = candidateLeft;
                    chosenRight = candidateRight;
                }
            }

            bestRow = chosenRow;
            var left = chosenLeft;
            var right = chosenRight;

            var thumbCentre = -1;
            for (var x = left; x <= right; x++)
            {
                var index = (bestRow * stride) + (x * 4);
                if (Bright(pixels[index], pixels[index + 1], pixels[index + 2]))
                {
                    thumbCentre = x;
                }
            }

            var trackWidth = right - left + 1;
            var filled = bestEnd - bestStart + 1;
            var ratio = trackWidth > 0 ? (double)filled / trackWidth : 0;
            return string.Format(
                System.Globalization.CultureInfo.InvariantCulture,
                "sliderPixels=track{0}px filled{1}px ratio{2:0.00} thumbAt{3}",
                trackWidth,
                filled,
                ratio,
                thumbCentre < 0 ? "none" : ((double)(right - thumbCentre) / trackWidth).ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "fromMin");
        }
        catch (Exception ex)
        {
            return "sliderPixels=error(" + ex.GetType().Name + ")";
        }
    }

    /// <summary>Finds the ends of the slider track on one pixel row, starting from the filled run.</summary>
    private static (int Left, int Right) WalkTrack(
        byte[] pixels,
        int stride,
        int width,
        int row,
        int accentStart,
        int accentEnd)
    {
        // The unfilled part of the track is anything clearly brighter than the card behind it, and it
        // includes the anti-aliased pixels beside the thumb. The filled part continues while the pixel
        // is still orange, which stops at the card edge rather than at the first blended pixel.
        var left = accentStart;
        while (left > 0)
        {
            var index = (row * stride) + ((left - 1) * 4);
            var sum = pixels[index] + pixels[index + 1] + pixels[index + 2];
            if (sum <= 200)
            {
                break;
            }

            left--;
        }

        var right = accentEnd;
        while (right < width - 1)
        {
            var index = (row * stride) + ((right + 1) * 4);
            if (pixels[index + 2] <= 150)
            {
                break;
            }

            right++;
        }

        return (left, right);
    }

    /// <summary>
    /// Reads the rendered bitmap back and says which half the brand mark landed in. The mark sits at
    /// the top of the right-hand rail in a right-to-left layout, so a mark in the left half means the
    /// capture came out mirrored and the picture is not usable as visual evidence.
    /// </summary>
    private static string MirrorStatus(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            var decoder = System.Windows.Media.Imaging.PngBitmapDecoder.Create(
                stream,
                System.Windows.Media.Imaging.BitmapCreateOptions.PreservePixelFormat,
                System.Windows.Media.Imaging.BitmapCacheOption.OnLoad);
            var frame = decoder.Frames[0];
            var converted = new System.Windows.Media.Imaging.FormatConvertedBitmap(
                frame, System.Windows.Media.PixelFormats.Bgra32, null, 0);

            var width = converted.PixelWidth;
            var height = converted.PixelHeight;
            var stride = width * 4;
            var pixels = new byte[stride * height];
            converted.CopyPixels(pixels, stride, 0);

            long left = 0;
            long right = 0;
            var scanRows = Math.Max(1, height / 4);
            for (var y = 0; y < scanRows; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var index = (y * stride) + (x * 4);
                    var blue = pixels[index];
                    var green = pixels[index + 1];
                    var red = pixels[index + 2];
                    if (red > 180 && green is > 60 and < 150 && blue < 90)
                    {
                        if (x < width / 2)
                        {
                            left++;
                        }
                        else
                        {
                            right++;
                        }
                    }
                }
            }

            if (left + right < 50)
            {
                return "mirror=unknown";
            }

            return right >= left ? "mirror=ok" : "mirror=flipped";
        }
        catch (Exception ex)
        {
            return "mirror=unknown (" + ex.GetType().Name + ")";
        }
    }

    /// <summary>
    /// Writes the home screen to a PNG in the theme it is given, then exits. It runs on the window's
    /// own loop: blocking the UI thread on an await deadlocks, which is what hung a whole CI job for
    /// fifteen minutes on the first attempt at this.
    /// </summary>
    private static void RunScreenshotHome(string path, string themeId)
    {
        var window = new MainWindow
        {
            Width = 1280,
            Height = 760,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0,
            Top = 0,
        };

        window.Loaded += async (_, _) =>
        {
            try
            {
                await window.RefreshForScreenshotAsync();
                if (!string.IsNullOrWhiteSpace(themeId))
                {
                    window.ApplyThemeForScreenshot(themeId);
                }

                await window.Dispatcher.InvokeAsync(
                    () => { },
                    System.Windows.Threading.DispatcherPriority.ApplicationIdle);
                window.UpdateLayout();

                var root = window.Content as System.Windows.FrameworkElement ?? window;
                RenderElementToPng(root, path);

                var coresFolder = System.IO.Path.Combine(AppPaths.DataRoot, "cores");
                var coreFiles = Directory.Exists(coresFolder) ? Directory.GetFiles(coresFolder).Length : 0;
                var discovered = new ZamanGames.Application.Diagnostics.CoreDiscoveryService()
                    .DiscoverAsync(coresFolder).GetAwaiter().GetResult();
                File.WriteAllText(
                    path + ".txt",
                    $"home: theme={themeId} {MirrorStatus(path)}{Environment.NewLine}" +
                    $"coresFolder={coresFolder} files={coreFiles} discovered={discovered.Cores.Count}{Environment.NewLine}" +
                    $"discoveredIds={string.Join(",", discovered.Cores.Select(c => c.CoreId))}{Environment.NewLine}");
                Console.WriteLine($"screenshot-home: {path} cores={discovered.Cores.Count} files={coreFiles}");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"screenshot-home failed: {ex.GetType().Name}: {ex.Message}");
            }

            window.Close();
            Current.Shutdown(0);
        };

        window.Show();
    }

    /// <summary>Scans one folder into the library the way the Add games button does, then exits.</summary>
    private static int AddGamesFolder(string folder)
    {
        try
        {
            var scanner = Services.GetRequiredService<ZamanGames.Application.Library.GameFileScanner>();
            var db = Services.GetRequiredService<ZamanGames.Database.ZamanDbContext>();
            var importer = new ZamanGames.Application.Library.GameLibraryImporter(db);
            var scan = scanner.ScanAsync(new[] { folder }, null, CancellationToken.None).GetAwaiter().GetResult();
            var summary = importer.ImportAsync(scan).GetAwaiter().GetResult();
            Console.WriteLine($"add-games: folder={folder} added={summary.Added} duplicates={summary.Duplicates} unsupported={summary.Unsupported}");
            return summary.Added > 0 ? 0 : 5;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Console.Error.WriteLine($"add-games failed: {ex.GetType().Name}: {ex.Message}");
            return 7;
        }
    }

    /// <summary>
    /// Walks the window through three of its own screens and then starts a real game in it, writing
    /// the window to a PNG every 150 ms. The clip is built from those frames, so what it shows is the
    /// window itself on this machine rather than a recording of a desktop that may not exist.
    /// </summary>
    private static void RunTourFrames(string directory, int playSeconds)
    {
        Directory.CreateDirectory(directory);
        var window = new MainWindow
        {
            Width = 1280,
            Height = 760,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Left = 0,
            Top = 0,
        };

        var frame = 0;
        var recording = true;
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
        timer.Tick += (_, _) =>
        {
            if (!recording)
            {
                return;
            }

            try
            {
                var root = window.Content as System.Windows.FrameworkElement ?? window;
                RenderElementToPng(root, Path.Combine(directory, $"frame-{frame:D4}.png"));
                frame++;
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ArgumentException)
            {
                Console.Error.WriteLine($"tour frame failed: {ex.GetType().Name}: {ex.Message}");
            }
        };

        window.Loaded += async (_, _) =>
        {
            timer.Start();
            try
            {
                await Task.Delay(TimeSpan.FromSeconds(3));
                await window.ShowLibraryForScreenshotAsync();
                await Task.Delay(TimeSpan.FromSeconds(3));
                await window.ShowCoresForScreenshotAsync();
                await Task.Delay(TimeSpan.FromSeconds(3));
                Console.WriteLine("tour game: " + await window.TourStartGameAsync());
                await Task.Delay(TimeSpan.FromSeconds(playSeconds));
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"tour step failed: {ex.GetType().Name}: {ex.Message}");
            }

            recording = false;
            timer.Stop();
            Console.WriteLine($"tour frames: {frame} written to {directory}");
            window.Close();
            Current.Shutdown(0);
        };

        window.Show();
    }

    /// <summary>Draws the first-paint window to a PNG, so it is looked at rather than assumed.</summary>
    private static int ScreenshotSplash(string path)
    {
        try
        {
            var window = new SplashWindow();
            window.Show();
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();

            var root = window.Content as System.Windows.FrameworkElement ?? window;
            RenderElementToPng(root, path);

            File.WriteAllText(
                path + ".txt",
                $"splash: {(int)root.ActualWidth}x{(int)root.ActualHeight} status={window.StatusLine()} {MirrorStatus(path)}{Environment.NewLine}");
            window.Close();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"screenshot-splash failed: {ex.GetType().Name}: {ex.Message}");
            return 7;
        }
    }

    private static int ScreenshotCores(string path, string size, string page)
    {
        try
        {
            // An optional WxH lets the same mode be pointed at a short window, which is the only way
            // to see what the screen does when the cards do not all fit.
            var shotWidth = 1400;
            var shotHeight = 820;
            if (!string.IsNullOrWhiteSpace(size))
            {
                var parts = size.Split('x', 'X');
                if (parts.Length == 2 &&
                    int.TryParse(parts[0], out var parsedWidth) &&
                    int.TryParse(parts[1], out var parsedHeight) &&
                    parsedWidth > 400 && parsedHeight > 300)
                {
                    shotWidth = parsedWidth;
                    shotHeight = parsedHeight;
                }
            }

            var window = new MainWindow
            {
                Width = shotWidth,
                Height = shotHeight,
                WindowStartupLocation = WindowStartupLocation.Manual,
                Left = 0,
                Top = 0,
            };
            window.Show();
            PumpDispatcher();
            switch (page)
            {
                case "consoles":
                    window.ShowConsolesForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "library":
                    window.ShowLibraryForScreenshotAsync().GetAwaiter().GetResult();
                    PumpDispatcher();
                    window.UpdateLayout();
                    PumpDispatcher();
                    break;
                case "favorites":
                    window.ShowFavoritesForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "recent":
                    window.ShowRecentForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "about":
                    window.ShowAboutForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "saves":
                    window.ShowSavesForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "emulators":
                    window.ShowEmulatorsForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "downloads":
                    window.ShowDownloadsForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "settings":
                    window.ShowSettingsForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                case "controller":
                    window.ShowControllerCenterForScreenshotAsync().GetAwaiter().GetResult();
                    break;
                default:
                    window.ShowCoresForScreenshotAsync().GetAwaiter().GetResult();
                    break;
            }

            // One pass through the dispatcher so the cards are laid out before the pixels are read.
            window.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
            window.UpdateLayout();

            // The window's own size includes its frame; rendering the window would cut the bottom of
            // the client area, which is the part that matters. Render the content instead.
            var root = window.Content as System.Windows.FrameworkElement ?? window;
            RenderElementToPng(root, path);

            // The layout's own numbers next to the picture: a CI job can print them, so the layout
            // can be judged from text when the image itself cannot be fetched.
            var facts = page switch
            {
                "consoles" => window.DescribeConsoleListLayout(),
                "library" => window.DescribeLibraryLayout(),
                "favorites" => "favorites: " + window.PageTitleForCheck(),
                "recent" => "recent: " + window.PageTitleForCheck(),
                "about" => "about: " + window.PageTitleForCheck(),
                "saves" => "saves: " + window.PageTitleForCheck(),
                "emulators" => window.DescribeEmulatorState(),
                "downloads" => "downloads: " + window.PageTitleForCheck(),
                "settings" => "settings: " + window.PageTitleForCheck(),
                "controller" => window.DescribeControllerCenter() + " " + MeasureSliderPixels(path),
                _ => window.DescribeCoreListLayout(),
            };
            File.WriteAllText(
                path + ".txt",
                facts + " " + window.DescribePageScroll() + " " + MirrorStatus(path) + Environment.NewLine);
            Console.WriteLine(facts);

            window.Close();
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"screenshot-cores failed: {ex.GetType().Name}: {ex.Message}");
            return 7;
        }
    }

}
