using System.IO;
using System.Windows;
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
        // Hidden mode: this same executable is the core host. One binary ships, and the code that
        // loads a core runs in its own process so a native fault cannot take the window with it.
        if (e.Args.Length > 0 && e.Args[0].Equals("--core-host", StringComparison.OrdinalIgnoreCase))
        {
            // Exit rather than Shutdown: the WPF application is not running yet in this mode, and
            // the exit code is what the app side reads to know the core faulted.
            Environment.Exit(ZamanGames.Application.Emulation.Hosting.CoreHostRunner.Run(e.Args[1..]));
            return;
        }

        Services = new AppServices();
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

        // Diagnostic mode used by CI on real Windows: play a real game through the app's own
        // composition (keyboard, waveOut sink, paced run loop) for a few seconds, report the
        // numbers in the log and exit without opening a window.
        var playIndex = Array.FindIndex(e.Args, a => string.Equals(a, "--play-test", StringComparison.OrdinalIgnoreCase));
        if (playIndex >= 0 && e.Args.Length > playIndex + 2)
        {
            Shutdown(RunPlayTest(e.Args[playIndex + 1], e.Args[playIndex + 2]));
            return;
        }

        base.OnStartup(e);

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
        new MainWindow().Show();
    }

    /// <summary>
    /// Plays a game for three seconds through the same pieces the window uses: the keyboard source,
    /// the waveOut sink, the session and the paced run loop. It returns 0 only when frames were
    /// really produced, so a machine without a sound device still passes (the panel would say so)
    /// while a core that never ran does not.
    /// </summary>
    private static int RunPlayTest(string corePath, string gamePath)
    {
        var input = new KeyboardInputSource();
        input.Press("X");
        using var audio = new AudioOutput();
        using var session = LibretroSession.Open(corePath, AppPaths.DataRoot, "ar", input, audio);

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
}
