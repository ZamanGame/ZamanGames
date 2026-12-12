using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Win32;
using ZamanGames.App.Theming;
using ZamanGames.App.Views;
using ZamanGames.Application.Controllers;
using ZamanGames.Application.Diagnostics;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Input;
using ZamanGames.Application.Library;
using ZamanGames.Core.Contracts;
using ZamanGames.Database;
using ZamanGames.Infrastructure;
using ZamanGames.Localization;

namespace ZamanGames.App;

/// <summary>
/// Phase 2 shell: real data only, six themes switched at runtime, Arabic and English with
/// correct direction. Navigation entries for later phases are inert on purpose.
/// </summary>
public partial class MainWindow : Window
{
    private readonly ThemeService _themes;
    private readonly SettingsStore _settings;
    private Localizer _localizer = new(AppLanguage.Arabic);

    // The core self-check: which core is being checked right now, and whether the core manager
    // screen is the page on show (so it can be redrawn as the checks move along).
    private string? _selfCheckCoreId;

    /// <summary>Cores this machine refused to run because a security setting blocks their JIT.</summary>
    private readonly HashSet<string> _jitBlockedBySecurity = new(StringComparer.OrdinalIgnoreCase);
    private bool _showingCores;
    private readonly CancellationTokenSource _selfCheckCancellation = new();
    private bool _suppressThemeEvent;

    // One keyboard source for the whole app: the control center tests it, and a game would read
    // the same instance, so the mapping proved on screen is the mapping a core gets.
    private readonly KeyboardInputSource _keyboard = new(portCount: 1);

    // The source the window feeds keys into: the built-in keyboard map, or the game's own mapping
    // when a controller profile applies to it.
    private KeyboardInputSource _activeInput;

    public MainWindow()
    {
        InitializeComponent();
        _themes = new ThemeService(System.Windows.Application.Current.Resources);
        _settings = App.Services.GetRequiredService<SettingsStore>();
        _activeInput = _keyboard;
        Loaded += OnLoaded;
        PreviewKeyDown += OnWindowPreviewKeyDown;
        PreviewKeyUp += OnWindowPreviewKeyUp;
        Deactivated += (_, _) => ReleaseKeyboard();
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var (language, _) = await _settings.GetLanguageAsync().ConfigureAwait(true);
        _localizer = new Localizer(string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.English
            : AppLanguage.Arabic);
        UiCulture.Apply(_localizer.Language);

        // The consoles screen has to agree with the evidence: a console whose only proof rows came
        // from Wine or the lab is not supported, whatever an older database says.
        try
        {
            await new ZamanGames.Application.Library.SystemVerificationService(
                    App.Services.GetRequiredService<ZamanDbContext>())
                .ApplyAsync()
                .ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or InvalidOperationException)
        {
            // The screen still opens; the next run tries again.
        }

        var theme = await _settings.GetThemeAsync().ConfigureAwait(true);
        ApplyTheme(theme, persist: false);
        PopulateThemeBox();

        await RefreshAsync().ConfigureAwait(true);

        // Five quiet seconds after the window is up, the cores prove themselves on this machine.
        // It runs in the background, one core at a time, and never blocks the window or a game.
        var settle = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(5),
        };
        settle.Tick += async (_, _) =>
        {
            settle.Stop();
            await RunCoreSelfCheckAsync().ConfigureAwait(true);
        };
        settle.Start();
    }

    /// <summary>
    /// Proves each installed core on this machine, once, using the user's own games. A core that
    /// already has a native Windows row is skipped, so this never repeats; a run that fails is
    /// logged and leaves the console unsupported.
    /// </summary>
    private async Task RunCoreSelfCheckAsync()
    {
        // Only a native Windows machine can produce the row this is for. Under Wine or on Linux the
        // check would run every launch and never change a status, so it does not start at all.
        // ZAMAN_SELF_CHECK=force exists for looking at the screen while it runs.
        var environment = HostEnvironment.Detect();
        var forced = string.Equals(
            Environment.GetEnvironmentVariable("ZAMAN_SELF_CHECK"),
            "force",
            StringComparison.OrdinalIgnoreCase);
        if (environment != ZamanGames.Domain.Enums.VerificationEnvironment.WindowsNative && !forced)
        {
            return;
        }

        try
        {
            var db = App.Services.GetRequiredService<ZamanDbContext>();
            var service = new ZamanGames.Application.Library.CoreSelfCheckService(db);
            var steps = await service.PlanAsync(AppPaths.CoresRoot, _selfCheckCancellation.Token).ConfigureAwait(true);
            if (steps.Count == 0)
            {
                return;
            }

            foreach (var step in steps)
            {
                if (_selfCheckCancellation.IsCancellationRequested)
                {
                    break;
                }

                _selfCheckCoreId = step.CoreId;
                if (_showingCores)
                {
                    await ShowCoresAsync().ConfigureAwait(true);
                }

                var result = await service
                    .RunAsync(step, RunVerifyCoreChildAsync, _selfCheckCancellation.Token)
                    .ConfigureAwait(true);

                _selfCheckCoreId = null;
                if (result.ExitCode == TimeoutExitCode)
                {
                    // A slow machine is not a broken one: it gets another go on the next launch
                    // instead of a verdict.
                    App.Services.GetRequiredService<ILogger<MainWindow>>().LogWarning(
                        new EventId(1101, "CORE_SELF_CHECK_SLOW"),
                        "core self-check took too long and will be retried: core={Core} console={Console}",
                        step.CoreId,
                        step.ConsoleSlug);
                }
                else if (result.ExitCode == GameRefusedExitCode)
                {
                    // The core started but would not take this particular game: that is a fact about
                    // the file, not a verdict on the core, and it is not written as one.
                    App.Services.GetRequiredService<ILogger<MainWindow>>().LogInformation(
                        new EventId(1104, "CORE_SELF_CHECK_GAME_REFUSED"),
                        "the core would not load this game, so nothing was proved: core={Core} console={Console} game={Game}",
                        step.CoreId,
                        step.ConsoleSlug,
                        step.GameTitle);
                }
                else if (result.ExitCode == SecurityBlockedExitCode && IsJitCore(step.CoreId))
                {
                    // A fail-fast in a core that compiles code: this machine's security settings
                    // stopped it, and the screen has to say so instead of pretending the core is
                    // broken or that the console works.
                    _jitBlockedBySecurity.Add(step.CoreId);
                    App.Services.GetRequiredService<ILogger<MainWindow>>().LogWarning(
                        new EventId(1105, "CORE_SELF_CHECK_SECURITY"),
                        "the system stopped this core's generated code: core={Core} console={Console} exit={Exit}",
                        step.CoreId,
                        step.ConsoleSlug,
                        result.ExitCode);
                }
                else if (!result.Passed)
                {
                    App.Services.GetRequiredService<ILogger<MainWindow>>().LogWarning(
                        new EventId(1100, "CORE_SELF_CHECK_FAILED"),
                        "core does not run on this machine: core={Core} console={Console} exit={Exit}",
                        step.CoreId,
                        step.ConsoleSlug,
                        result.ExitCode);
                }
                else
                {
                    App.Services.GetRequiredService<ILogger<MainWindow>>().LogInformation(
                        new EventId(1102, "CORE_SELF_CHECK_PASSED"),
                        "core proved itself on this machine: core={Core} console={Console}",
                        step.CoreId,
                        step.ConsoleSlug);
                }

                if (_showingCores)
                {
                    await ShowCoresAsync().ConfigureAwait(true);
                }
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            App.Services.GetRequiredService<ILogger<MainWindow>>().LogWarning(
                new EventId(1103, "CORE_SELF_CHECK_ERROR"),
                "core self-check stopped: {Type}: {Message}",
                ex.GetType().Name,
                ex.Message);
        }
    }

    private const int TimeoutExitCode = 124;

    /// <summary>The child's exit code when the core loaded but refused the game it was given.</summary>
    private const int GameRefusedExitCode = 3;

    /// <summary>The Windows fail-fast code a JIT core dies with when its generated code is rejected.</summary>
    private const int SecurityBlockedExitCode = -1073740791;

    private static bool IsJitCore(string coreId) =>
        coreId.Equals("flycast", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// One check, in this same executable's child mode: the core runs out of process, so a core that
    /// dies cannot take the window with it. The wait is generous on purpose - a slow machine is
    /// given time, and only a real non-zero exit counts as a failure.
    /// </summary>
    private static async Task<int> RunVerifyCoreChildAsync(
        ZamanGames.Application.Library.CoreSelfCheckStep step,
        CancellationToken cancellationToken)
    {
        var exe = Environment.ProcessPath;
        if (string.IsNullOrEmpty(exe))
        {
            return 3;
        }

        var start = new System.Diagnostics.ProcessStartInfo(exe)
        {
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var argument in new[] { "--verify-core", step.CorePath, step.RomPath, "300", step.ConsoleSlug, step.GameTitle })
        {
            start.ArgumentList.Add(argument);
        }

        using var process = System.Diagnostics.Process.Start(start);
        if (process is null)
        {
            return 4;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromMinutes(10));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch (InvalidOperationException)
            {
                // The process had already gone.
            }

            return TimeoutExitCode;
        }

        return process.ExitCode;
    }

    private void PopulateThemeBox()
    {
        _suppressThemeEvent = true;
        ThemeBox.Items.Clear();
        foreach (var theme in _themes.Themes)
        {
            ThemeBox.Items.Add(new ComboBoxItem { Content = theme.DisplayName(_localizer.RightToLeft), Tag = theme.Id });
        }

        var index = _themes.Themes.ToList().FindIndex(t => t.Id == _themes.CurrentThemeId);
        ThemeBox.SelectedIndex = index < 0 ? 0 : index;
        _suppressThemeEvent = false;
    }

    private void ApplyTheme(string themeId, bool persist)
    {
        _themes.Apply(themeId);
        if (persist)
        {
            _ = _settings.SetThemeAsync(_themes.CurrentThemeId);
        }
    }

    private async void OnThemeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressThemeEvent || ThemeBox.SelectedItem is not ComboBoxItem item || item.Tag is not string themeId)
        {
            return;
        }

        ApplyTheme(themeId, persist: true);
        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RunFileCheckAsync(ZamanGames.App.Views.GameLibraryView view)
    {
        view.SetCheckBusy(true);
        try
        {
            var db = App.Services.GetRequiredService<ZamanDbContext>();
            var health = new LibraryHealthService(db);
            var report = await Task.Run(() => health.CheckAsync()).ConfigureAwait(true);

            // A missing file is often the same file on a drive that came back under another
            // letter. Only a unique name+size match is re-attached automatically; more than one
            // candidate is left for the user to choose, and nothing is ever guessed.
            var reattached = 0;
            var ambiguous = 0;
            foreach (var id in report.MissingGameIds)
            {
                var candidates = await health.FindInOtherRootsAsync(id).ConfigureAwait(true);
                if (candidates.Count == 1 && await health.RelocateAsync(id, candidates[0]).ConfigureAwait(true))
                {
                    reattached++;
                }
                else if (candidates.Count > 1)
                {
                    ambiguous++;
                }
            }

            var status = reattached > 0
                ? string.Format(CultureInfo.CurrentCulture, _localizer["library.checkedFilesMoved"], report.Checked, report.Missing, reattached)
                : string.Format(CultureInfo.CurrentCulture, _localizer["library.checkedFiles"], report.Checked, report.Missing);

            if (ambiguous > 0)
            {
                status += " " + string.Format(CultureInfo.CurrentCulture, _localizer["library.checkedFilesAmbiguous"], ambiguous);
            }

            await ShowLibraryAsync(status).ConfigureAwait(true);
        }
        finally
        {
            view.SetCheckBusy(false);
        }
    }

    private async void OnControlCenterClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await ShowControllerCenterAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Feeds a key press into the pad while the control center is open. The pad is the same object a
    /// core would poll, so the line that appears is the button a game would see.
    /// </summary>
    private void OnWindowPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (PageHost.Content is GameSessionView)
        {
            _activeInput.Press(e.Key.ToString());
            return;
        }

        if (PageHost.Content is not DiagnosticsView view || !_activeInput.Press(e.Key.ToString()))
        {
            return;
        }

        view.ShowPressedButtons(
            ZamanGames.Application.Emulation.Input.RetroPadNames.Describe(_activeInput.Poll(0)),
            _localizer["diag.inputNone"]);
    }

    private void OnWindowPreviewKeyUp(object sender, System.Windows.Input.KeyEventArgs e)
    {
        if (PageHost.Content is GameSessionView)
        {
            _activeInput.Release(e.Key.ToString());
            return;
        }

        if (PageHost.Content is not DiagnosticsView view || !_activeInput.Release(e.Key.ToString()))
        {
            return;
        }

        view.ShowPressedButtons(
            ZamanGames.Application.Emulation.Input.RetroPadNames.Describe(_activeInput.Poll(0)),
            _localizer["diag.inputNone"]);
    }

    /// <summary>
    /// Drops every held button when the window loses focus: a key-up that lands on another window
    /// would otherwise leave the pad held forever.
    /// </summary>
    private void ReleaseKeyboard()
    {
        _activeInput.ReleaseAll();
        if (PageHost.Content is DiagnosticsView view)
        {
            view.ShowPressedButtons(null, _localizer["diag.inputNone"]);
        }
    }

    /// <summary>
    /// Control center: the installation checks, run on the UI thread only for the final paint.
    /// The cores folder is the one under the app's data root; discovery never loads a core.
    /// </summary>
    private async Task ShowDiagnosticsAsync()
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var coresPath = Path.Combine(AppPaths.DataRoot, "cores");
        var service = new ZamanGames.Application.Diagnostics.DiagnosticsService(
            db,
            AppPaths.DataRoot,
            audioFactory: new ZamanGames.App.Audio.WaveOutAudioSinkFactory(),
            keyMap: _keyboard.Map);
        var report = await Task.Run(() => service.RunAsync(coresPath)).ConfigureAwait(true);

        var ok = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var warn = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        var failed = (System.Windows.Media.Brush)FindResource("DangerBrush");

        var view = new ZamanGames.App.Views.DiagnosticsView();
        view.Load(
            report.Checks,
            _localizer["diag.title"],
            _localizer["diag.rerun"],
            _localizer["diag.hint"],
            // The detail is a path, a number or a file name: isolated so a Latin value inside an
            // Arabic sentence keeps its order on screen.
            check => string.Format(
                CultureInfo.CurrentCulture,
                _localizer[check.Id],
                ZamanGames.Localization.Bidi.Isolate(check.Detail)),
            severity => severity switch
            {
                ZamanGames.Application.Diagnostics.CheckSeverity.Ok => _localizer["diag.ok"],
                ZamanGames.Application.Diagnostics.CheckSeverity.Warning => _localizer["diag.warning"],
                _ => _localizer["diag.failed"],
            },
            severity => severity switch
            {
                ZamanGames.Application.Diagnostics.CheckSeverity.Ok => ok,
                ZamanGames.Application.Diagnostics.CheckSeverity.Warning => warn,
                _ => failed,
            },
            string.Format(
                CultureInfo.CurrentCulture,
                _localizer["diag.summary"],
                report.Checks.Count,
                report.Checks.Count(c => c.Severity == ZamanGames.Application.Diagnostics.CheckSeverity.Ok),
                report.Checks.Count(c => c.Severity == ZamanGames.Application.Diagnostics.CheckSeverity.Warning),
                report.Checks.Count(c => c.Severity == ZamanGames.Application.Diagnostics.CheckSeverity.Failed)));

        view.ShowTestPattern(
            ZamanGames.Application.Emulation.LibretroTestPattern.Rgb565Bars(),
            _localizer["diag.displayCheck"]);

        _keyboard.ReleaseAll();
        view.SetInputLabels(
            _localizer["diag.inputTitle"],
            _localizer["diag.inputHint"],
            _localizer["diag.inputNone"]);

        view.RerunRequested += async (_, _) => await ShowDiagnosticsAsync().ConfigureAwait(true);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("diag.title");
    }

    private async void OnFavoritesClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSectionAsync(
            _localizer["nav.favorites"],
            _localizer["favorites.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["favorites.summary"],
                _localizer.Count("games", content.GameCount)),
            db => new LibrarySectionService(db).FavoritesAsync()).ConfigureAwait(true);

    private async void OnRecentClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSectionAsync(
            _localizer["nav.recent"],
            _localizer["recent.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["recent.summary"],
                _localizer.Count("games", content.GameCount)),
            db => new LibrarySectionService(db).RecentlyPlayedAsync()).ConfigureAwait(true);

    private async void OnArcadeClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSectionAsync(
            _localizer["nav.arcade"],
            _localizer["arcade.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["arcade.summary"],
                _localizer.Count("games", content.GameCount)),
            db => new LibrarySectionService(db).ArcadeAsync()).ConfigureAwait(true);

    private async void OnRetroClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSectionAsync(
            _localizer["nav.retro"],
            _localizer["retro.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["eras.joiner"],
                _localizer.Count("games", content.GameCount),
                _localizer.Count("consoles", content.ConsoleCount)),
            db => new LibrarySectionService(db).EraAsync()).ConfigureAwait(true);

    /// <summary>
    /// A browsing section: real rows from the library, a count of what it was built from, and an
    /// honest empty state. No placeholder content and no invented games.
    /// </summary>
    private async Task ShowSectionAsync(
        string title,
        string emptyText,
        Func<ZamanGames.Application.Library.SectionContent, string> summary,
        Func<ZamanDbContext, Task<ZamanGames.Application.Library.SectionContent>> load)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var content = await load(db).ConfigureAwait(true);

        var view = new ZamanGames.App.Views.SectionView();
        view.Load(content, summary(content), content.GameCount, _localizer, emptyText);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        PageTitleText.Text = title;
    }

    private ZamanGames.Application.Downloads.DownloadQueue? _downloadQueue;

    /// <summary>One queue for the whole window, so a download started anywhere is visible here.</summary>
    private ZamanGames.Application.Downloads.DownloadQueue Downloads =>
        _downloadQueue ??= new ZamanGames.Application.Downloads.DownloadQueue(
            Path.Combine(AppPaths.DataRoot, "downloads"));

    private async void OnSettingsClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSettingsAsync().ConfigureAwait(true);

    /// <summary>The controller screen's own numbers, for a CI job that cannot see the picture.</summary>
    public string DescribeControllerCenter()
    {
        if (PageHost.Content is not ZamanGames.App.Views.ControllerCenterView view)
        {
            return "controller: page not shown";
        }

        return "controller: " + view.DescribeState();
    }

    public async Task ShowControllerCenterForScreenshotAsync() => await ShowControllerCenterAsync().ConfigureAwait(true);

    /// <summary>
    /// Controller centre. Every number on it comes from the database, and a dead zone dragged here is
    /// written to the mapping it belongs to, so what the screen shows is what the launch path uses.
    /// </summary>
    private ZamanGames.Application.Input.IPadSource? _padSource;

    private ZamanGames.Application.Downloads.CoreDownloadCoordinator? _coreDownloads;

    /// <summary>
    /// The download queue the app actually uses. One queue, one coordinator, created on first use:
    /// a second queue would mean two downloads of the same core racing into the same folder.
    /// </summary>
    private ZamanGames.Application.Downloads.CoreDownloadCoordinator CoreDownloads
    {
        get
        {
            if (_coreDownloads is not null)
            {
                return _coreDownloads;
            }

            var queue = new ZamanGames.Application.Downloads.DownloadQueue(
                Path.Combine(AppPaths.DataRoot, "downloads"));
            var service = new ZamanGames.Application.Downloads.CoreDownloadService(queue, AppPaths.CoresRoot);
            _coreDownloads = new ZamanGames.Application.Downloads.CoreDownloadCoordinator(queue, service);
            _coreDownloads.Finished += result =>
            {
                App.Services.Logger.LogInformation(
                    new EventId(1110, "CORE_DOWNLOAD"),
                    "core download {Slug} ended {State} path={Path} detail={Detail}",
                    result.CoreSlug,
                    result.State,
                    result.CorePath ?? "-",
                    result.Detail ?? "-");
            };
            return _coreDownloads;
        }
    }

    /// <summary>
    /// The pad the program reads. On Windows that is the XInput device; anywhere else it is a source
    /// with nothing behind it, which reports that honestly instead of pretending a pad is there.
    /// </summary>
    private ZamanGames.Application.Input.IPadSource PadSource
    {
        get
        {
            if (_padSource is not null)
            {
                return _padSource;
            }

            _padSource = OperatingSystem.IsWindows()
                ? new ZamanGames.Application.Input.XInputPadSource()
                : new ZamanGames.Application.Input.FakePadSource("none", "no pad source");
            return _padSource;
        }
    }

    private async Task ShowControllerCenterAsync(string? status = null)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var service = new ZamanGames.Application.Controllers.ControllerCenterService(db);

        // The device table is brought in step with what is plugged in before the screen is drawn, so
        // the list is what the machine reports rather than what was there last time.
        await new ZamanGames.Application.Input.ControllerDeviceRegistry(db)
            .SyncAsync(PadSource)
            .ConfigureAwait(true);

        var devices = await service.DevicesAsync().ConfigureAwait(true);
        var maps = await service.MapsAsync().ConfigureAwait(true);

        var view = new ZamanGames.App.Views.ControllerCenterView();
        view.Load(_localizer, devices, maps, status);

        var bindings = new ZamanGames.Application.Input.PadBindingService(db, PadSource);

        view.SelfCheckRequested += (_, _) =>
        {
            var check = bindings.SelfCheck(Array.Empty<uint>());
            view.ShowSelfCheck(ZamanGames.Application.Input.PadSelfCheckReport.Format(check));
        };

        view.BindRequested += async (_, action) =>
        {
            var target = maps.FirstOrDefault(map => map.IsDefault) ?? maps.FirstOrDefault();
            if (target is null)
            {
                await ShowControllerCenterAsync(_localizer["controller.noMaps"]).ConfigureAwait(true);
                return;
            }

            await ShowControllerCenterAsync(_localizer["controller.binding"]).ConfigureAwait(true);
            var button = await bindings.CaptureAsync(TimeSpan.FromSeconds(8)).ConfigureAwait(true);
            if (button is null)
            {
                await ShowControllerCenterAsync(_localizer["controller.bindTimeout"]).ConfigureAwait(true);
                return;
            }

            var result = await bindings.BindAsync(target.Id, action, button.Value).ConfigureAwait(true);
            var message = result switch
            {
                ZamanGames.Application.Input.BindResult.Bound =>
                    string.Format(CultureInfo.CurrentCulture, _localizer["controller.bound"], action, _localizer.Number(button.Value)),
                ZamanGames.Application.Input.BindResult.ButtonAlreadyUsed => _localizer["controller.bindTaken"],
                _ => _localizer["controller.bindTimeout"],
            };

            await ShowControllerCenterAsync(message).ConfigureAwait(true);
        };

        view.DeadZoneChanged += async (_, change) =>
        {
            var result = await service.SetDeadZoneAsync(change.ProfileId, change.DeadZone).ConfigureAwait(true);
            if (result == ZamanGames.Application.Controllers.DeadZoneResult.OutOfRange)
            {
                await ShowControllerCenterAsync(_localizer["controller.deadZoneRange"]).ConfigureAwait(true);
            }
        };

        view.DefaultMapRequested += async (_, _) =>
        {
            var created = await service.EnsureDefaultMapAsync().ConfigureAwait(true);
            await ShowControllerCenterAsync(
                created > 0 ? _localizer["controller.defaultCreated"] : _localizer["controller.defaultExists"]).ConfigureAwait(true);
        };

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.controllerCenter");
    }

    /// <summary>The settings screen, opened the same way a click would open it.</summary>
    public async Task ShowSettingsForScreenshotAsync() => await ShowSettingsAsync().ConfigureAwait(true);

    private async Task ShowSettingsAsync(string? pathStatus = null)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var paths = new ZamanGames.Application.Storage.DataPathService(db);
        var rows = await paths.ListAsync().ConfigureAwait(true);

        var view = new ZamanGames.App.Views.SettingsView();
        view.Load(
            _localizer,
            _themes,
            _themes.CurrentThemeId,
            rows,
            pathStatus,
            switchLanguage: () => OnLanguageClicked(this, new RoutedEventArgs()),
            switchTheme: id => ApplyTheme(id, persist: true),
            openStorage: () => _ = ShowStorageLocationsAsync());

        view.PathChangeRequested += async (_, kind) =>
        {
            var dialog = new OpenFolderDialog { Title = _localizer["settings.pathChange"] };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var before = rows.First(row => row.Kind == kind).CurrentPath;
            var result = await paths.SetAsync(kind, dialog.FolderName).ConfigureAwait(true);
            var reloaded = await paths.ListAsync().ConfigureAwait(true);
            var after = reloaded.First(row => row.Kind == kind);

            // The new folder only takes effect for code that reads it after this point, so the paths
            // the running app uses are refreshed here rather than at the next start.
            AppPaths.ApplyOverrides(reloaded
                .Where(row => row.IsOverridden)
                .Select(row => new KeyValuePair<ZamanGames.Application.Storage.DataPathKind, string>(row.Kind, row.CurrentPath)));
            Environment.SetEnvironmentVariable("ZAMAN_SYSTEM_DIR", AppPaths.SystemRoot);

            var status = result switch
            {
                ZamanGames.Application.Storage.DataPathChangeResult.Moved =>
                    string.Format(CultureInfo.CurrentCulture, _localizer["settings.pathMoved"], before, after.CurrentPath, after.EntryCount),
                ZamanGames.Application.Storage.DataPathChangeResult.Reset =>
                    string.Format(CultureInfo.CurrentCulture, _localizer["settings.pathReset"], after.CurrentPath, after.EntryCount),
                ZamanGames.Application.Storage.DataPathChangeResult.SameAsCurrent => _localizer["settings.pathSame"],
                ZamanGames.Application.Storage.DataPathChangeResult.TargetNotEmpty => _localizer["settings.pathNotEmpty"],
                ZamanGames.Application.Storage.DataPathChangeResult.NotAbsolute => _localizer["settings.pathNotAbsolute"],
                ZamanGames.Application.Storage.DataPathChangeResult.EmptyPath => _localizer["settings.pathEmpty"],
                _ => _localizer["settings.pathFailed"],
            };

            await ShowSettingsAsync(status).ConfigureAwait(true);
        };

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.settings");
    }

    private async void OnDownloadsClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowDownloadsAsync().ConfigureAwait(true);

    /// <summary>The downloads screen, opened the same way a click would open it.</summary>
    public async Task ShowDownloadsForScreenshotAsync() => await ShowDownloadsAsync().ConfigureAwait(true);

    private Task ShowDownloadsAsync()
    {
        var view = new ZamanGames.App.Views.DownloadsView();
        view.Load(Downloads, _localizer, _localizer.Digits);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.downloads");
        return Task.CompletedTask;
    }

    private async void OnEmulatorsClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowEmulatorsAsync().ConfigureAwait(true);

    /// <summary>The emulator manager, opened the same way a click would open it.</summary>
    public async Task ShowEmulatorsForScreenshotAsync() => await ShowEmulatorsAsync().ConfigureAwait(true);

    /// <summary>
    /// Emulator manager: every engine this version targets, its licence, and whether it is on this
    /// machine. An engine that is not here says so - the screen never shows an engine as ready when
    /// nothing was installed.
    /// </summary>
    private Task ShowEmulatorsAsync()
    {
        var rows = new List<ZamanGames.Application.Library.SectionRow>();
        foreach (var engine in ZamanGames.Application.Emulation.EngineCatalog.All)
        {
            var present = !engine.RunsAsOwnApplication &&
                          File.Exists(Path.Combine(AppPaths.CoresRoot, engine.CoreFile));
            var state = engine.RunsAsOwnApplication
                ? _localizer["emu.process"]
                : present
                    ? _localizer["emu.installed"]
                    : _localizer["emu.missing"];

            rows.Add(new ZamanGames.Application.Library.SectionRow(
                engine.Name,
                1,
                engine.Licence + " — " + state,
                null));
        }

        var content = new ZamanGames.Application.Library.SectionContent(rows.Count, 0, rows);
        var view = new ZamanGames.App.Views.SectionView();
        view.Load(
            content,
            string.Format(
                CultureInfo.CurrentCulture,
                _localizer["emu.summary"],
                _localizer.Count("systems", rows.Count)),
            rows.Count,
            _localizer,
            _localizer["emu.empty"]);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.emulators");
        return Task.CompletedTask;
    }

    private async void OnCoresClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await ShowCoresAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Core manager. It lists the cores actually on the machine, with the file and size they really
    /// are, and the consoles a real session has proved them on - a core nothing has run yet says so
    /// instead of looking installed and ready.
    /// </summary>
    /// <summary>
    /// Opens the core manager for a screenshot. Used by the Windows CI to look at the screen on a
    /// real Windows machine instead of under Wine, which is only a layout spot-check.
    /// </summary>
    public async Task ShowCoresForScreenshotAsync() => await ShowCoresAsync().ConfigureAwait(true);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SetCursorPos(int x, int y);

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern void mouse_event(uint flags, uint dx, uint dy, uint data, System.UIntPtr extra);

    /// <summary>
    /// Opens the core manager, finds the download button for a missing core in the visual tree, and
    /// clicks the middle of the rectangle it really occupies with the mouse, so the click travels the
    /// same path a person's click does. Reports the rectangle and whether the queue started.
    /// </summary>
    public async Task<string> ClickCoreDownloadAsync(string coreSlug)
    {
        await ShowCoresAsync().ConfigureAwait(true);
        UpdateLayout();

        var button = FindByAutomationId(this, "CoreDownloadButton_" + coreSlug);
        if (button is null)
        {
            return $"coreButton: slug={coreSlug} found=False";
        }

        // The first layout pass can still move a row once the fonts resolve, which is why a press
        // measured immediately after building the screen can land on a neighbour. Wait until the
        // rectangle holds still across two reads before measuring it.
        var stable = false;
        var previous = new Rect(double.NaN, double.NaN, double.NaN, double.NaN);
        for (var pass = 0; pass < 12 && !stable; pass++)
        {
            UpdateLayout();
            var at = button.TransformToAncestor(this).Transform(new Point(0, 0));
            var now = new Rect(at.X, at.Y, button.ActualWidth, button.ActualHeight);
            stable = now == previous;
            previous = now;
            if (!stable)
            {
                await Task.Delay(120);
            }
        }

        var origin = button.TransformToAncestor(this).Transform(new Point(0, 0));
        var middle = PointToScreen(new Point(origin.X + (button.ActualWidth / 2), origin.Y + (button.ActualHeight / 2)));
        var x = (int)Math.Round(middle.X);
        var y = (int)Math.Round(middle.Y);

        Activate();
        Focus();

        var local = new Point(origin.X + (button.ActualWidth / 2), origin.Y + (button.ActualHeight / 2));
        var hit = InputHitTest(local) as System.Windows.FrameworkElement;
        var hitText = hit is null
            ? "none"
            : hit.GetType().Name + "/" + (System.Windows.Automation.AutomationProperties.GetName(hit) ?? "-");

        // What is under the point has to be the button that was measured, or the press proves
        // nothing: a layout that moved between measuring and pressing lands on a neighbour, and the
        // queue then shows a different core's archive than the one that was asked for.
        var hitButton = NearestButton(hit);
        var hitId = hitButton is null
            ? "none"
            : System.Windows.Automation.AutomationProperties.GetAutomationId(hitButton);

        // A right-to-left window mirrors its coordinates, and the hit test and the transform do not
        // always agree about which space a point is in. Rather than assume, the mirrored point is
        // tried as well and the one that lands on this button is the one that gets pressed.
        var targetId = "CoreDownloadButton_" + coreSlug;
        if (hitId != targetId)
        {
            var mirrored = new Point(ActualWidth - local.X, local.Y);
            var mirrorHit = NearestButton(InputHitTest(mirrored) as System.Windows.FrameworkElement);
            var mirrorId = mirrorHit is null
                ? "none"
                : System.Windows.Automation.AutomationProperties.GetAutomationId(mirrorHit);
            if (mirrorId == targetId)
            {
                local = mirrored;
                origin = new Point(mirrored.X - (button.ActualWidth / 2), mirrored.Y - (button.ActualHeight / 2));
                hit = InputHitTest(local) as System.Windows.FrameworkElement;
                hitButton = mirrorHit;
                hitId = mirrorId;
                hitText += " mirrored";
            }
        }

        if (hitId != targetId)
        {
            UpdateLayout();
            await Task.Delay(150);
            origin = button.TransformToAncestor(this).Transform(new Point(0, 0));
            local = new Point(origin.X + (button.ActualWidth / 2), origin.Y + (button.ActualHeight / 2));
            middle = PointToScreen(local);
            x = (int)Math.Round(middle.X);
            y = (int)Math.Round(middle.Y);
            hit = InputHitTest(local) as System.Windows.FrameworkElement;
            hitButton = NearestButton(hit);
            hitId = hitButton is null
                ? "none"
                : System.Windows.Automation.AutomationProperties.GetAutomationId(hitButton);
            hitText += " remeasured";
        }

        // The rectangle and the press have to be compared in the same coordinate system. The rect is
        // measured inside the window; the press happens on the screen. PointToScreen and PointFromScreen
        // must therefore round-trip: if they do not, the window moved between measuring and pressing,
        // and the press would land on whatever is now at those screen coordinates.
        // The centre is taken from the two screen-space corners of the button, not from transforming
        // one window-space point: that keeps the press inside the same rectangle Windows hit-tests,
        // even when the window sits partly off the screen or the screen scale is not 100%.
        var topLeftScreen = PointToScreen(new Point(0, 0));
        var bottomRightScreen = PointToScreen(new Point(button.ActualWidth, button.ActualHeight));
        var screenCentre = new Point(
            (topLeftScreen.X + bottomRightScreen.X) / 2,
            (topLeftScreen.Y + bottomRightScreen.Y) / 2);
        var back = PointFromScreen(screenCentre);
        var roundTrip = (Math.Abs(back.X - local.X) < 1.5) && (Math.Abs(back.Y - local.Y) < 1.5);
        var roundTripText = roundTrip ? "ok" : $"off({Math.Round(back.X - local.X)},{Math.Round(back.Y - local.Y)})";
        var screenTopLeft = PointToScreen(new Point(origin.X, origin.Y));
        var rectScreen = $"{Math.Round(screenTopLeft.X)},{Math.Round(screenTopLeft.Y)}," +
                         $"{Math.Round(button.ActualWidth)}x{Math.Round(button.ActualHeight)}";
        var inside = screenCentre.X >= screenTopLeft.X && screenCentre.X <= screenTopLeft.X + button.ActualWidth &&
                     screenCentre.Y >= screenTopLeft.Y && screenCentre.Y <= screenTopLeft.Y + button.ActualHeight;

        // The press coordinates come from the final point, after any mirroring or remeasuring. Taking
        // them earlier was the bug: the press used a point measured before the point was corrected,
        // and landed on the neighbouring button.
        x = (int)Math.Round(screenCentre.X);
        y = (int)Math.Round(screenCentre.Y);
        if (!inside)
        {
            var windowOrigin = PointToScreen(new Point(0, 0));
            x = (int)Math.Round(windowOrigin.X + local.X);
            y = (int)Math.Round(windowOrigin.Y + local.Y);
        }

        // A picture of the screen with the point marked: the only way to settle whether the point is
        // on the button being measured or on its neighbour. The target's rectangle is outlined in
        // blue, whatever the hit test found is outlined in green, and the press point is a red cross.
        var shotPath = Environment.GetEnvironmentVariable("ZAMAN_CLICK_SHOT");
        if (!string.IsNullOrWhiteSpace(shotPath))
        {
            try
            {
                var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(this);
                var target = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX),
                    (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY),
                    96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY,
                    System.Windows.Media.PixelFormats.Pbgra32);
                target.Render(this);

                var visual = new System.Windows.Media.DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    dc.DrawImage(target, new Rect(0, 0, ActualWidth, ActualHeight));
                    var blue = new System.Windows.Media.Pen(System.Windows.Media.Brushes.DodgerBlue, 2);
                    var green = new System.Windows.Media.Pen(System.Windows.Media.Brushes.LimeGreen, 2);
                    var red = new System.Windows.Media.Pen(System.Windows.Media.Brushes.Red, 2);
                    dc.DrawRectangle(null, blue, new Rect(origin.X, origin.Y, button.ActualWidth, button.ActualHeight));
                    if (hitButton is not null && hitId != targetId)
                    {
                        var hitOrigin = hitButton.TransformToAncestor(this).Transform(new Point(0, 0));
                        dc.DrawRectangle(null, green, new Rect(hitOrigin.X, hitOrigin.Y, hitButton.ActualWidth, hitButton.ActualHeight));
                    }

                    dc.DrawLine(red, new Point(local.X - 14, local.Y), new Point(local.X + 14, local.Y));
                    dc.DrawLine(red, new Point(local.X, local.Y - 14), new Point(local.X, local.Y + 14));
                }

                var marked = new System.Windows.Media.Imaging.RenderTargetBitmap(
                    (int)Math.Ceiling(ActualWidth * dpi.DpiScaleX),
                    (int)Math.Ceiling(ActualHeight * dpi.DpiScaleY),
                    96 * dpi.DpiScaleX, 96 * dpi.DpiScaleY,
                    System.Windows.Media.PixelFormats.Pbgra32);
                marked.Render(visual);

                var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
                encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(marked));
                Directory.CreateDirectory(Path.GetDirectoryName(shotPath)!);
                using var stream = File.Create(shotPath);
                encoder.Save(stream);
                Console.WriteLine($"coreButtonShot: {shotPath}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"coreButtonShot: failed {ex.GetType().Name}: {ex.Message}");
            }
        }

        var before = CoreDownloads.Queue.Items.Count;
        var beforeIds = CoreDownloads.Queue.Items.Select(i => i.Id).ToHashSet();
        Console.WriteLine(
            $"coreButton: slug={coreSlug} found=True rect={Math.Round(origin.X)},{Math.Round(origin.Y)}," +
            $"{Math.Round(button.ActualWidth)}x{Math.Round(button.ActualHeight)} click={x},{y} hit={hitText} hitId={hitId} stable={stable} rectScreen={rectScreen} centreInRect={inside} roundTrip={roundTripText}");

        // A real press at the middle of the rectangle the button really occupies. The first press on
        // an inactive window only activates it, so the press is repeated once the window is active.
        var via = "none";
        for (var attempt = 0; attempt < 2 && via == "none"; attempt++)
        {
            SetCursorPos(x, y);
            await Task.Delay(250);
            mouse_event(0x0002, 0, 0, 0, System.UIntPtr.Zero);
            mouse_event(0x0004, 0, 0, 0, System.UIntPtr.Zero);

            var pressedAt = DateTime.UtcNow.AddSeconds(4);
            while (DateTime.UtcNow < pressedAt && CoreDownloads.Queue.Items.Count <= before)
            {
                await Task.Delay(100);
            }

            if (CoreDownloads.Queue.Items.Count > before)
            {
                via = attempt == 0 ? "mouse" : "mouse-after-activate";
            }
        }

        // If the press did not land, the same button is invoked through the accessibility pattern a
        // screen reader uses. That separates "the press never reached the window" from "the button
        // itself does nothing", which are two very different defects.
        if (via == "none")
        {
            var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(button);
            var provider = (System.Windows.Automation.Provider.IInvokeProvider)peer.GetPattern(
                System.Windows.Automation.Peers.PatternInterface.Invoke);
            provider.Invoke();

            var invokedAt = DateTime.UtcNow.AddSeconds(6);
            while (DateTime.UtcNow < invokedAt && CoreDownloads.Queue.Items.Count <= before)
            {
                await Task.Delay(100);
            }

            if (CoreDownloads.Queue.Items.Count > before)
            {
                via = "invoke-pattern";
            }
        }


        // The new item is the one that was not there before. Matching on the file name looked
        // reasonable and was wrong: the archive is named for the core but not with its slug, so a
        // started download reported state=none and the check called a working button broken.
        var added = CoreDownloads.Queue.Items.FirstOrDefault(i => !beforeIds.Contains(i.Id));
        var state = added is null ? "none" : added.State.ToString();
        var fileName = added?.FileName ?? "-";

        return $"coreButtonResult: slug={coreSlug} via={via} itemsBefore={before} itemsAfter={CoreDownloads.Queue.Items.Count} file={fileName} state={state}";
    }

    private static System.Windows.Controls.Button? NearestButton(System.Windows.DependencyObject? element)
    {
        var current = element;
        while (current is not null)
        {
            if (current is System.Windows.Controls.Button button)
            {
                return button;
            }

            current = System.Windows.Media.VisualTreeHelper.GetParent(current);
        }

        return null;
    }

    private static System.Windows.Controls.Button? FindByAutomationId(System.Windows.DependencyObject root, string id)
    {
        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (var index = 0; index < count; index++)
        {
            var child = System.Windows.Media.VisualTreeHelper.GetChild(root, index);
            if (child is System.Windows.Controls.Button candidate &&
                System.Windows.Automation.AutomationProperties.GetAutomationId(candidate) == id)
            {
                return candidate;
            }

            var found = FindByAutomationId(child, id);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }

    private async void OnSavesClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowSavesAsync().ConfigureAwait(true);

    /// <summary>The save manager, opened the same way a click would open it.</summary>
    public async Task ShowSavesForScreenshotAsync() => await ShowSavesAsync().ConfigureAwait(true);

    /// <summary>
    /// Save manager: what is actually on disk for each game, in-game saves and save states listed as
    /// the two different things they are. A game with neither does not appear, so the screen cannot
    /// suggest a save that does not exist.
    /// </summary>
    private async Task ShowSavesAsync()
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var store = new ZamanGames.Application.Saves.SaveDataStore(Path.Combine(AppPaths.DataRoot, "saves"));

        var games = await db.Games
            .AsNoTracking()
            .Include(g => g.ConsoleSystem)
            .OrderBy(g => g.Title)
            .ToListAsync()
            .ConfigureAwait(true);

        var rows = new List<ZamanGames.Application.Library.SectionRow>();
        foreach (var game in games)
        {
            var battery = store.DescribeBattery(game.Id);
            var state = store.DescribeState(game.Id);
            if (battery is null && state is null)
            {
                continue;
            }

            var parts = new List<string>();
            if (battery is not null)
            {
                parts.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["saves.battery"],
                    _localizer.Digits(FormatSize(battery.SizeBytes))));
            }

            if (state is not null)
            {
                parts.Add(string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["saves.state"],
                    _localizer.Digits(FormatSize(state.SizeBytes))));
            }

            rows.Add(new ZamanGames.Application.Library.SectionRow(
                game.Title,
                1,
                (game.ConsoleSystem?.NameAr ?? game.ConsoleSystem?.NameEn ?? "") + " — " + string.Join(" · ", parts),
                game.Id));
        }

        var content = new ZamanGames.Application.Library.SectionContent(rows.Count, 0, rows);
        var view = new ZamanGames.App.Views.SectionView();
        view.Load(
            content,
            string.Format(
                CultureInfo.CurrentCulture,
                _localizer["saves.summary"],
                _localizer.Count("games", rows.Count)),
            rows.Count,
            _localizer,
            _localizer["saves.empty"]);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.saves");
    }

    private static string FormatSize(long bytes) =>
        bytes >= 1024 * 1024
            ? string.Format(CultureInfo.CurrentCulture, "{0:0.0} MB", bytes / (1024.0 * 1024.0))
            : string.Format(CultureInfo.CurrentCulture, "{0:0.0} KB", bytes / 1024.0);

    private async void OnAboutClicked(object sender, System.Windows.Input.MouseButtonEventArgs e) =>
        await ShowAboutAsync().ConfigureAwait(true);

    /// <summary>The about screen, opened the same way a click would open it.</summary>
    public async Task ShowAboutForScreenshotAsync() => await ShowAboutAsync().ConfigureAwait(true);

    private Task ShowAboutAsync()
    {
        var view = new ZamanGames.App.Views.AboutView();
        view.Load(_localizer, AppPaths.DataRoot, _localizer.Digits);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.about");
        return Task.CompletedTask;
    }

    /// <summary>How many of the target engines are actually on this machine, as a number.</summary>
    public string DescribeEmulatorState()
    {
        var all = ZamanGames.Application.Emulation.EngineCatalog.All;
        var present = all.Count(e => !e.RunsAsOwnApplication &&
                                     File.Exists(Path.Combine(AppPaths.CoresRoot, e.CoreFile)));
        var process = all.Count(e => e.RunsAsOwnApplication);
        return $"emulators: engines={all.Length} coresPresent={present} runAsOwnApp={process} coresRoot={AppPaths.CoresRoot}";
    }

    /// <summary>The title the page currently shows, so a check can name the screen it captured.</summary>
    public string PageTitleForCheck() => PageTitleText.Text;

    /// <summary>The favourites screen, opened the same way a click would open it.</summary>
    public async Task ShowFavoritesForScreenshotAsync() =>
        await ShowSectionAsync(
            _localizer["nav.favorites"],
            _localizer["favorites.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["favorites.summary"],
                _localizer.Count("games", content.GameCount)),
            db => new LibrarySectionService(db).FavoritesAsync()).ConfigureAwait(true);

    /// <summary>The recently played screen, opened the same way a click would open it.</summary>
    public async Task ShowRecentForScreenshotAsync() =>
        await ShowSectionAsync(
            _localizer["nav.recent"],
            _localizer["recent.empty"],
            content => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["recent.summary"],
                _localizer.Count("games", content.GameCount)),
            db => new LibrarySectionService(db).RecentlyPlayedAsync()).ConfigureAwait(true);

    /// <summary>Shows the library for the same kind of check, without a user clicking.</summary>
    /// <summary>The home screen's own data, loaded the way the window loads it, for a screenshot.</summary>
    public Task RefreshForScreenshotAsync() => RefreshAsync();

    /// <summary>
    /// Applies a theme without saving it - a picture is not a choice the person made - and moves the
    /// picker to it, because the picture has to show the screen a person would see in that theme,
    /// including the picker's own label.
    /// </summary>
    public void ApplyThemeForScreenshot(string themeId)
    {
        ApplyTheme(themeId, persist: false);
        PopulateThemeBox();
    }

    public async Task ShowLibraryForScreenshotAsync()
    {
        await ShowLibraryAsync().ConfigureAwait(true);
        // A picture taken straight after the list is filled catches it half laid out: the first run
        // photographed three of nine cards. The dispatcher is allowed to finish the layout first.
        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        UpdateLayout();
        await Dispatcher.InvokeAsync(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        UpdateLayout();
    }

    /// <summary>The library grid's own numbers, for the same reason as the other screens'.</summary>
    public string DescribeLibraryLayout() =>
        PageHost.Content is ZamanGames.App.Views.GameLibraryView view
            ? view.DescribeGridLayout()
            : "library grid: not on screen";

    /// <summary>Shows the console screen for the same kind of check, without a user clicking.</summary>
    public async Task ShowConsolesForScreenshotAsync() => await ShowConsolesAsync().ConfigureAwait(true);

    /// <summary>The console screen's own layout numbers, for the same reason as the core list's.</summary>
    public string DescribeConsoleListLayout() =>
        PageHost.Content is ZamanGames.App.Views.ConsoleListView view
            ? view.DescribeListLayout()
            : "console list: not on screen";

    /// <summary>
    /// The numbers behind the core manager's layout, so a claim about it can be checked without a
    /// picture: how tall the visible area is, how tall each card is, and whether the bottom edge cuts
    /// a card in half.
    /// </summary>
    public string DescribeCoreListLayout()
    {
        if (PageHost.Content is not System.Windows.Controls.ScrollViewer host ||
            host.Content is not System.Windows.Controls.StackPanel cards)
        {
            return "core list: not on screen";
        }

        var heights = cards.Children.OfType<FrameworkElement>()
            .Select(c => Math.Round(c.ActualHeight + c.Margin.Top + c.Margin.Bottom, 1))
            .ToList();
        var viewport = Math.Round(host.ActualHeight, 1);
        var slot = Math.Round(PageHost.ActualHeight, 1);
        var total = Math.Round(heights.Sum(), 1);

        var fitted = 0.0;
        var whole = 0;
        foreach (var height in heights)
        {
            if (fitted + height > viewport + 0.5)
            {
                break;
            }

            fitted += height;
            whole++;
        }

        var clipped = total > viewport + 0.5 && viewport - fitted > 0.5;
        var cardHeights = cards.Children.OfType<System.Windows.Controls.Border>()
            .Select(c => Math.Round(c.ActualHeight + c.Margin.Top + c.Margin.Bottom, 1))
            .ToList();

        return $"core list: elements={heights.Count} cards={cardHeights.Count} cardHeight={cardHeights.FirstOrDefault()} " +
               $"slot={slot} viewport={viewport} total={total} fittedElements={whole} clipped={clipped}";
    }

    private async Task ShowCoresAsync()
    {
        _showingCores = true;
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var panel = new System.Windows.Controls.StackPanel { Orientation = System.Windows.Controls.Orientation.Vertical };

        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = _localizer["cores.title"],
            FontSize = 26,
            FontWeight = System.Windows.FontWeights.Bold,
            Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
            Margin = new Thickness(0, 0, 0, 6),
        });

        panel.Children.Add(new System.Windows.Controls.TextBlock
        {
            Text = _localizer["cores.subtitle"],
            Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 18),
        });

        var files = Directory.Exists(AppPaths.CoresRoot)
            ? Directory.GetFiles(AppPaths.CoresRoot).OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToArray()
            : Array.Empty<string>();

        var proofs = await db.CoreVerifications
            .GroupBy(v => new { v.CoreId, v.Environment })
            .Select(g => new { g.Key.CoreId, g.Key.Environment, Count = g.Count() })
            .ToListAsync()
            .ConfigureAwait(true);

        // A core the app supports but cannot find is offered for download, with the button that asks
        // the queue for it. Nothing is fetched until the user presses it.
        var missing = new[]
            {
                "fceumm", "snes9x", "mgba", "genesis_plus_gx",
            }
            .Where(slug => !files.Any(file => Path.GetFileName(file).StartsWith(slug + "_", StringComparison.OrdinalIgnoreCase)))
            .ToList();

        if (missing.Count > 0)
        {
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = _localizer["cores.missing"],
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 8),
            });

            var row = new System.Windows.Controls.WrapPanel { Margin = new Thickness(0, 0, 0, 16) };
            foreach (var slug in missing)
            {
                var button = new System.Windows.Controls.Button
                {
                    Content = new System.Windows.Controls.TextBlock { Text = _localizer["cores.download"] + " " + slug },
                    Height = 30,
                    Padding = new Thickness(12, 0, 12, 0),
                    Margin = new Thickness(0, 0, 8, 8),
                };

                // The download button carries an id so a check can find the real control in the tree
                // and click its centre, instead of guessing screen coordinates from a screenshot.
                System.Windows.Automation.AutomationProperties.SetAutomationId(button, "CoreDownloadButton_" + slug);
                System.Windows.Automation.AutomationProperties.SetName(button, "download " + slug);

                var coreSlug = slug;
                button.Click += async (_, _) =>
                {
                    CoreDownloads.Enqueue(coreSlug);
                    await ShowCoresAsync().ConfigureAwait(true);
                };
                row.Children.Add(button);
            }

            panel.Children.Add(row);
        }

        if (files.Length == 0)
        {
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = _localizer["cores.empty"],
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
            });
        }
        else
        {
            panel.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = _localizer.Digits(string.Format(CultureInfo.CurrentCulture, _localizer["cores.count"], files.Length)),
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(0, 0, 0, 12),
            });
        }

        foreach (var file in files)
        {
            var coreId = ZamanGames.Application.Emulation.CoreOptionDefaults.CoreIdFromPath(file);
            var size = new FileInfo(file).Length;
            var checkingNow = string.Equals(_selfCheckCoreId, coreId, StringComparison.OrdinalIgnoreCase);
            var rows = proofs
                .Where(p => string.Equals(p.CoreId, coreId, StringComparison.OrdinalIgnoreCase))
                .ToList();
            var provedOnWindows = rows
                .Where(p => p.Environment == ZamanGames.Domain.Enums.VerificationEnvironment.WindowsNative)
                .Sum(p => p.Count);
            var provedElsewhere = rows
                .Where(p => p.Environment != ZamanGames.Domain.Enums.VerificationEnvironment.WindowsNative)
                .Sum(p => p.Count);

            var row = new System.Windows.Controls.Border
            {
                Background = (System.Windows.Media.Brush)FindResource("SurfaceBrush"),
                CornerRadius = new CornerRadius(12),
                Padding = new Thickness(18, 14, 18, 14),
                Margin = new Thickness(0, 0, 0, 10),
            };

            var text = new System.Windows.Controls.StackPanel();
            text.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = Path.GetFileName(file),
                FontSize = 16,
                Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush"),
            });
            text.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = _localizer.Digits(string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["cores.size"],
                    string.Format(CultureInfo.CurrentCulture, "{0:0.0}", size / (1024.0 * 1024.0)))),
                FontSize = 13,
                Foreground = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush"),
                Margin = new Thickness(0, 4, 0, 0),
            });
            text.Children.Add(new System.Windows.Controls.TextBlock
            {
                Text = checkingNow
                    ? _localizer["cores.selfCheckShort"]
                    : _jitBlockedBySecurity.Contains(coreId)
                    ? _localizer["cores.needsSecuritySetting"]
                    : provedOnWindows > 0
                    ? provedElsewhere > 0
                        ? string.Format(
                            CultureInfo.CurrentCulture,
                            _localizer["cores.nativeAndLab"],
                            string.Format(CultureInfo.CurrentCulture, _localizer["cores.proven"], _localizer.Count("systems", provedOnWindows)),
                            string.Format(CultureInfo.CurrentCulture, _localizer["cores.labOnly"], _localizer.Count("checks", provedElsewhere)))
                        : string.Format(CultureInfo.CurrentCulture, _localizer["cores.proven"], _localizer.Count("systems", provedOnWindows))
                    : provedElsewhere > 0
                        ? string.Format(CultureInfo.CurrentCulture, _localizer["cores.labOnly"], _localizer.Count("checks", provedElsewhere))
                        : _localizer["cores.unproven"],
                FontSize = 13,
                // Green means proved on Windows, the machine the app ships to. Gray means it is not,
                // whatever else the row might say. Orange is reserved for work in progress.
                Foreground = (System.Windows.Media.Brush)FindResource(
                    checkingNow ? "TextSecondaryBrush" : provedOnWindows > 0 ? "SuccessBrush" : "TextSecondaryBrush"),
                Margin = new Thickness(0, 4, 0, 0),
            });

            row.Child = text;
            panel.Children.Add(row);
        }

        // Room under the last card, so the list can be scrolled clear of the bottom edge.
        panel.Margin = new Thickness(0, 0, 0, 28);

        var host = new System.Windows.Controls.ScrollViewer
        {
            Content = panel,
            Padding = new Thickness(0, 0, 0, 8),
            VerticalScrollBarVisibility = System.Windows.Controls.ScrollBarVisibility.Auto,
        };

        PageHost.Content = host;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.cores");

        // A card half-visible at the bottom edge reads as a broken screen. The list's own height is
        // pinned to a whole number of cards instead, so whatever does not fit is reachable by
        // scrolling and nothing is ever sliced in half.
        SnapListToWholeCards(host, panel);
        host.SizeChanged += (_, _) => SnapListToWholeCards(host, panel);
    }

    /// <summary>
    /// Sizes the scrolling area to a whole number of cards. The available height is read from the
    /// page host, not from the scrolling area itself, so writing the height cannot feed back into
    /// the measurement that produced it. Cards are counted one by one rather than by a single
    /// average, because a card whose text wraps is taller than its neighbours.
    /// </summary>
    private void SnapListToWholeCards(System.Windows.Controls.ScrollViewer host, System.Windows.Controls.StackPanel cards)
    {
        if (cards.Children.Count == 0 || PageHost.ActualHeight <= 0)
        {
            return;
        }

        var available = PageHost.ActualHeight - host.Padding.Top - host.Padding.Bottom - cards.Margin.Bottom;
        if (available <= 0)
        {
            return;
        }

        var heights = cards.Children.OfType<FrameworkElement>()
            .Select(c => c.ActualHeight + c.Margin.Top + c.Margin.Bottom)
            .ToList();
        if (heights.Any(h => h <= 1))
        {
            return;
        }

        var fitted = 0.0;
        var whole = 0;
        foreach (var height in heights)
        {
            if (fitted + height > available + 0.5)
            {
                break;
            }

            fitted += height;
            whole++;
        }

        if (whole == 0)
        {
            return;
        }

        var content = heights.Sum();
        if (content <= available + 0.5)
        {
            if (!double.IsNaN(host.Height))
            {
                host.ClearValue(FrameworkElement.HeightProperty);
            }

            return;
        }

        var target = Math.Round(fitted, 1);
        // NaN means no height has been set yet, and every comparison against NaN is false, which
        // would leave the list at whatever size it happened to have.
        if (double.IsNaN(host.Height) || Math.Abs(host.Height - target) > 0.5)
        {
            host.VerticalAlignment = VerticalAlignment.Top;
            host.Height = target;
        }
    }

    private async void OnConsolesClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await ShowConsolesAsync().ConfigureAwait(true);
    }

    /// <summary>
    /// Console screen. The status shown is the catalog's, not a wish: a system reads "supported"
    /// only when a real core runs it, which today none does.
    /// </summary>
    private async Task ShowConsolesAsync()
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var service = new ZamanGames.Application.Library.ConsoleCatalogService(db);
        var consoles = await service.ListAsync().ConfigureAwait(true);
        var withGames = await service.CountWithGamesAsync().ConfigureAwait(true);

        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var secondary = (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        var danger = (System.Windows.Media.Brush)FindResource("DangerBrush");
        var success = (System.Windows.Media.Brush)FindResource("SuccessBrush");

        var view = new ZamanGames.App.Views.ConsoleListView();
        view.Load(
            consoles,
            withGames,
            _localizer["nav.consoles"],
            _localizer["consoles.summary"],
            count => count == 0 ? _localizer["consoles.noGames"] : _localizer.Digits(_localizer.Count("games", count)),
            status => status switch
            {
                ZamanGames.Domain.Enums.SupportStatus.Supported => _localizer["consoles.status.supported"],
                ZamanGames.Domain.Enums.SupportStatus.InDevelopment => _localizer["consoles.status.inDevelopment"],
                ZamanGames.Domain.Enums.SupportStatus.Experimental => _localizer["consoles.status.experimental"],
                _ => _localizer["consoles.status.planned"],
            },
            // One colour per meaning, and no two meanings share one: green for supported, orange
            // for in development, purple for experimental, grey for planned.
            status => status switch
            {
                ZamanGames.Domain.Enums.SupportStatus.Supported => success,
                ZamanGames.Domain.Enums.SupportStatus.InDevelopment => accent,
                ZamanGames.Domain.Enums.SupportStatus.Experimental => (System.Windows.Media.Brush)FindResource("SecondaryBrush"),
                _ => secondary,
            },
            _localizer.Digits);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.consoles");
    }

    private CancellationTokenSource? _storageScanCancellation;

    /// <summary>
    /// Storage locations screen. Every action here is bookkeeping over the roots table: adding a
    /// folder, dropping one, choosing the primary, checking reachability, and one scan that covers
    /// all reachable roots. Removing a root never removes a game record.
    /// </summary>
    private async Task ShowStorageLocationsAsync(string? status = null)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var service = new ZamanGames.Application.Storage.StorageLocationService(db);
        var roots = await service.ListAsync().ConfigureAwait(true);

        var view = new ZamanGames.App.Views.StorageLocationsView();
        view.Load(
            roots,
            _localizer["storage.addFolder"],
            _localizer["storage.remove"],
            _localizer["storage.setPrimary"],
            _localizer["storage.scanAll"],
            _localizer["library.cancelScan"],
            _localizer["storage.primary"],
            _localizer["nav.library"],
            _localizer["storage.available"],
            _localizer["storage.unavailable"],
            _localizer["storage.empty"],
            (System.Windows.Media.Brush)FindResource("AccentBrush"),
            (System.Windows.Media.Brush)FindResource("DangerBrush"),
            _localizer["storage.hint"],
            _localizer["storage.title"],
            _localizer["storage.gameCount"]);

        if (!string.IsNullOrEmpty(status))
        {
            view.SetStatus(status!);
        }

        view.AddFolderRequested += async (_, _) =>
        {
            var dialog = new OpenFolderDialog { Title = _localizer["storage.addFolder"] };
            if (dialog.ShowDialog(this) != true)
            {
                return;
            }

            var result = await service.AddAsync(dialog.FolderName).ConfigureAwait(true);
            var message = result switch
            {
                ZamanGames.Application.Storage.StorageAddResult.Added =>
                    string.Format(CultureInfo.CurrentCulture, _localizer["storage.added"], dialog.FolderName),
                ZamanGames.Application.Storage.StorageAddResult.AlreadyTracked => _localizer["storage.duplicate"],
                ZamanGames.Application.Storage.StorageAddResult.NotADirectory => _localizer["storage.notADirectory"],
                _ => _localizer["storage.notADirectory"],
            };

            await ShowStorageLocationsAsync(message).ConfigureAwait(true);
        };

        view.RemoveRequested += async (_, id) =>
        {
            await service.RemoveAsync(id).ConfigureAwait(true);
            await ShowStorageLocationsAsync().ConfigureAwait(true);
        };

        view.SetPrimaryRequested += async (_, id) =>
        {
            await service.SetPrimaryAsync(id).ConfigureAwait(true);
            await ShowStorageLocationsAsync().ConfigureAwait(true);
        };

        view.ScanAllRequested += async (_, _) => await RunStorageScanAsync(view, service).ConfigureAwait(true);
        view.CancelScanRequested += (_, _) => _storageScanCancellation?.Cancel();

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("storage.title");
    }

    private async Task RunStorageScanAsync(
        ZamanGames.App.Views.StorageLocationsView view,
        ZamanGames.Application.Storage.StorageLocationService service)
    {
        view.SetBusy(true);
        _storageScanCancellation = new CancellationTokenSource();

        try
        {
            var summary = await Task
                .Run(() => service.ScanAllAsync(null, _storageScanCancellation.Token), _storageScanCancellation.Token)
                .ConfigureAwait(true);

            var message = string.Format(
                CultureInfo.CurrentCulture,
                _localizer["storage.scanned"],
                summary.Roots,
                summary.Added,
                summary.Duplicates,
                summary.Unsupported);

            if (summary.UnavailableRoots.Count > 0)
            {
                message += " " + string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["storage.unreachable"],
                    string.Join("، ", summary.UnavailableRoots));
            }

            await ShowStorageLocationsAsync(message).ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            await ShowStorageLocationsAsync(_localizer["storage.scanCancelled"]).ConfigureAwait(true);
        }
        finally
        {
            _storageScanCancellation?.Dispose();
            _storageScanCancellation = null;
        }
    }

    private async Task ShowLibraryAsync(string? checkStatus = null)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var favorites = await new LibraryFavoritesService(db).ListAsync().ConfigureAwait(true);
        var records = await db.Games
            .Include(g => g.ConsoleSystem)
            .Include(g => g.Artwork)
            .OrderBy(g => g.Title)
            .ToListAsync()
            .ConfigureAwait(true);

        var rows = records.Select(g => new GameCard(
                g.Id,
                g.Title,
                g.ConsoleSystem?.NameAr ?? string.Empty,
                g.Status == ZamanGames.Domain.Enums.GameStatus.MissingFile ? _localizer["library.missingFile"] : string.Empty,
                g.FilePath,
                g.Artwork.FirstOrDefault(a => a.IsPrimary && a.Kind == ZamanGames.Domain.Enums.ArtworkKind.Cover)?.Path,
                favorites.Contains(g.Id)))
            .ToList();

        var consoles = rows.Select(r => r.ConsoleName).Distinct().OrderBy(n => n).ToList();
        var view = new GameLibraryView();
        view.Load(
            rows,
            consoles,
            _localizer["nav.library"],
            _localizer["library.empty"],
            new[] { _localizer["library.sortTitleAsc"], _localizer["library.sortTitleDesc"], _localizer["library.sortConsole"] },
            _localizer["library.checkFiles"],
            _localizer["library.searchPlaceholder"],
            _localizer["library.favoritesOnly"],
            _localizer["storage.open"],
            _localizer["library.allConsoles"]);
        view.CheckFilesRequested += async (_, _) => await RunFileCheckAsync(view).ConfigureAwait(true);
        view.GameEditRequested += async (_, card) => await ShowGameDetailsAsync(card).ConfigureAwait(true);
        view.FavoriteToggleRequested += async (_, card) => await ToggleFavoriteAsync(card).ConfigureAwait(true);
        view.StorageRequested += async (_, _) => await ShowStorageLocationsAsync().ConfigureAwait(true);
        if (!string.IsNullOrEmpty(checkStatus))
        {
            view.SetCheckStatus(checkStatus!);
        }
        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("nav.library");
    }

    private async Task ToggleFavoriteAsync(GameCard card)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        await new LibraryFavoritesService(db).ToggleAsync(card.Id).ConfigureAwait(true);
        await ShowLibraryAsync().ConfigureAwait(true);
    }

    private async Task ShowGameDetailsAsync(GameCard card)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var plays = await new PlayHistoryService(db).ForGameAsync(card.Id).ConfigureAwait(true);
        var historyLines = plays
            .Select(p => string.Format(
                CultureInfo.CurrentCulture,
                _localizer["details.historyLine"],
                ZamanGames.Localization.PlayHistoryText.When(_localizer, p.StartedAt.ToLocalTime()),
                p.DurationSeconds is int seconds
                    ? ZamanGames.Localization.PlayHistoryText.Duration(_localizer, seconds)
                    : _localizer["details.historyOpen"]))
            .ToList();

        var view = new ZamanGames.App.Views.GameDetailsView();
        view.Load(
            card.Id,
            card.Title,
            card.ConsoleName,
            card.FilePath,
            card.CoverPath,
            _localizer["details.title"],
            _localizer["details.nameLabel"],
            _localizer["details.path"],
            _localizer["details.noCover"],
            _localizer["details.pickArtwork"],
            _localizer["details.save"],
            _localizer["details.cancel"],
            _localizer["details.history"],
            _localizer["details.historyEmpty"],
            historyLines);

        view.SetPlayLabel(_localizer["details.play"]);
        view.PlayRequested += async (_, _) => await PlayGameAsync(view, card).ConfigureAwait(true);
        view.SaveRequested += async (_, _) => await SaveGameDetailsAsync(view, card).ConfigureAwait(true);
        view.CancelRequested += async (_, _) => await ShowLibraryAsync().ConfigureAwait(true);
        view.PickArtworkRequested += async (_, _) => await PickArtworkAsync(view).ConfigureAwait(true);

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        SetPageTitle("details.title");
    }

    /// <summary>
    /// Runs a game on the core that covers its system. The core comes from the cores folder and is
    /// chosen by the system it declares; when there is none, the details panel says so with the
    /// reason instead of a play button that does nothing.
    /// </summary>
    private async Task PlayGameAsync(ZamanGames.App.Views.GameDetailsView? details, GameCard card)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var game = await db.Games
            .Include(g => g.ConsoleSystem)
            .FirstOrDefaultAsync(g => g.Id == card.Id)
            .ConfigureAwait(true);

        if (game is null)
        {
            details?.SetStatus(string.Format(CultureInfo.CurrentCulture, _localizer["play.failed"], "unknown game"));
            return;
        }

        // Firmware is the user's to supply and ours to look for. When it is missing the screen says
        // which names and which folder, and nothing is downloaded on their behalf.
        var bios = new ZamanGames.Application.Bios.BiosService(AppPaths.DataRoot).Check(game.ConsoleSystem?.Slug);
        if (bios.NeedsBios && !bios.Satisfied)
        {
            details?.SetStatus(string.Format(
                CultureInfo.CurrentCulture,
                _localizer["play.biosMissing"],
                game.ConsoleSystem?.NameAr ?? string.Empty,
                ZamanGames.Localization.Bidi.Isolate(bios.FolderPath),
                ZamanGames.Localization.Bidi.Isolate(string.Join("، ", bios.Missing))));
            return;
        }

        var coresPath = Path.Combine(AppPaths.DataRoot, "cores");
        var report = await new CoreDiscoveryService().DiscoverAsync(coresPath).ConfigureAwait(true);
        var choice = CoreResolver.ForSystem(report, game.ConsoleSystem?.Slug);
        if (!choice.Found || choice.Core is null)
        {
            // The reason is said in the user's language: the resolver's own sentence is English
            // diagnostics, and an English clause inside an Arabic line reads as a broken screen.
            var reason = choice.Code switch
            {
                ZamanGames.Application.Emulation.CoreChoiceReason.NoSystem => _localizer["play.noCore.noSystem"],
                ZamanGames.Application.Emulation.CoreChoiceReason.NoCoresFolder => string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["play.noCore.folder"],
                    ZamanGames.Localization.Bidi.Isolate(choice.Detail ?? string.Empty)),
                ZamanGames.Application.Emulation.CoreChoiceReason.NoCoreForSystem => string.Format(
                    CultureInfo.CurrentCulture,
                    _localizer["play.noCore.system"],
                    ZamanGames.Localization.Bidi.Isolate(choice.Detail ?? string.Empty)),
                _ => _localizer["play.noCore.noSystem"],
            };
            details?.SetStatus(reason);
            return;
        }

        // A core is native code from somewhere else. Running it once in its own process first means
        // a fault costs a sentence on this screen instead of the whole window.
        var crash = await Task.Run(() => CorePreflight.Check(choice.Core.Path, game.FilePath)).ConfigureAwait(true);
        if (crash is not null)
        {
            // A core that needs a graphics context has not crashed: it said it cannot run here. The
            // screen says that instead of putting "crashed" around it.
            var template = crash == "preflight.needsGraphics" ? "play.coreNeedsGraphics" : "play.coreCrashed";
            details?.SetStatus(crash == "preflight.needsGraphics"
                ? string.Format(CultureInfo.CurrentCulture, _localizer[template], choice.Core.CoreId)
                : string.Format(CultureInfo.CurrentCulture, _localizer[template], choice.Core.CoreId, _localizer[crash]));
            return;
        }

        var view = new GameSessionView();
        view.SetLabels(
            _localizer["play.stop"],
            _localizer[ZamanGames.Application.Emulation.Input.ControllerHint.KeyFor(game.ConsoleSystem?.Slug)],
            _localizer["play.frames"],
            _localizer["play.rate"],
            _localizer["play.audio"],
            _localizer["play.audioUnavailable"],
            (System.Windows.Media.Brush)FindResource("DangerBrush"),
            _localizer["play.saveState"],
            _localizer["play.loadState"],
            _localizer["play.stateSaved"],
            _localizer["play.stateLoaded"],
            _localizer["play.stateNone"],
            _localizer["play.stateFailed"],
            _localizer["play.audioNoDevice"]);

        // A controller mapping made for this game, then for its console, then the global one; with
        // none of them the built-in keyboard map applies and the panel says so.
        var profileChoice = await new ControllerProfileService(db)
            .ResolveAsync(game.Id, game.ConsoleSystemId)
            .ConfigureAwait(true);
        var mapping = profileChoice.Found
            ? ControllerProfileService.ReadMapping(profileChoice.Profile!)
            : Array.Empty<KeyValuePair<string, uint>>();
        _activeInput = mapping.Count > 0
            ? new KeyboardInputSource(RetroPadKeyMap.FromPairs(mapping))
            : _keyboard;

        // The pad plays alongside the keyboard: a button held on either reaches the core, and neither
        // replaces the other. The session is handed the combined source.
        var sessionInput = new ZamanGames.Application.Emulation.Input.CombinedInputSource(
            _activeInput,
            new ZamanGames.Application.Emulation.Input.PadInputSource(PadSource));

        var controlsLabel = profileChoice.Level switch
        {
            ZamanGames.Domain.Enums.ControllerProfileScope.Game => _localizer["play.controlsGame"],
            ZamanGames.Domain.Enums.ControllerProfileScope.Console => _localizer["play.controlsConsole"],
            ZamanGames.Domain.Enums.ControllerProfileScope.Global => _localizer["play.controlsGlobal"],
            _ => _localizer["play.controlsDefault"],
        };

        _activeInput.ReleaseAll();
        var saves = new ZamanGames.Application.Saves.SaveDataStore(Path.Combine(AppPaths.DataRoot, "saves"));
        var error = view.Start(
            choice.Core.Path,
            game.FilePath,
            sessionInput,
            new ZamanGames.App.Audio.WaveOutAudioSinkFactory(),
            game.Id,
            saves);
        if (error is not null)
        {
            view.Dispose();
            details?.SetStatus(string.Format(
                CultureInfo.CurrentCulture,
                _localizer["play.failed"],
                ZamanGames.Localization.Bidi.Isolate(error)));
            return;
        }

        var history = new PlayHistoryService(db);
        var historyId = await history.RecordStartAsync(game.Id, DateTimeOffset.UtcNow).ConfigureAwait(true);

        view.SetSlots(
            _localizer["play.slot"],
            _localizer["play.slotEmpty"],
            _localizer["play.slotInfo"],
            _localizer["play.deleteState"],
            _localizer["play.stateDeleted"]);
        view.SetControls(controlsLabel);
        view.Stopped += async (_, _) =>
        {
            _activeInput.ReleaseAll();
            _activeInput = _keyboard;
            await history.RecordEndAsync(historyId, DateTimeOffset.UtcNow, "user stopped").ConfigureAwait(true);

            // A run that delivered real frames is the evidence behind calling this console
            // supported. It is recorded here, from the session that produced it, so the status on
            // the consoles screen comes from a game that actually ran.
            var verification = new ZamanGames.Application.Library.SystemVerificationService(db);
            await verification.RecordRunAsync(
                game.ConsoleSystemId,
                choice.Core.CoreId,
                view.FramesDelivered,
                view.ActualFps,
                game.Id,
                game.Title,
                environment: HostEnvironment.Detect()).ConfigureAwait(true);

            await ShowLibraryAsync().ConfigureAwait(true);
        };

        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        PageTitleText.Text = game.Title;
    }

    /// <summary>
    /// CI recording: walks the window through its own screens and then starts a real game in it,
    /// through the same path the play button takes, so a recording shows the product in use.
    /// </summary>
    public async Task<string> TourStartGameAsync()
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var games = await db.Games
            .Include(g => g.ConsoleSystem)
            .OrderBy(g => g.Title)
            .Take(50)
            .ToListAsync()
            .ConfigureAwait(true);
        var game = games.FirstOrDefault(g => g.ConsoleSystemId > 0);
        if (game is null)
        {
            return "no-game";
        }

        var card = new GameCard(
            game.Id,
            game.Title,
            game.ConsoleSystem?.NameAr ?? string.Empty,
            FilePath: game.FilePath);
        await PlayGameAsync(null, card).ConfigureAwait(true);
        return $"started game={game.Title}";
    }

    private async Task PickArtworkAsync(ZamanGames.App.Views.GameDetailsView view)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Title = _localizer["details.pickArtwork"],
            Filter = "Images (*.png;*.jpg;*.jpeg;*.webp;*.bmp)|*.png;*.jpg;*.jpeg;*.webp;*.bmp",
            CheckFileExists = true,
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        view.SetBusy(true);
        try
        {
            var db = App.Services.GetRequiredService<ZamanDbContext>();
            var root = Path.Combine(AppPaths.DataRoot, "artwork");
            var result = await new GameMetadataService(db)
                .ImportArtworkAsync(view.GameId, dialog.FileName, root)
                .ConfigureAwait(true);

            view.SetStatus(result.Ok ? _localizer["details.artworkSaved"] : _localizer[result.MessageKey]);
            if (result.Ok)
            {
                var refreshed = await FindCardAsync(view.GameId).ConfigureAwait(true);
                if (refreshed is not null)
                {
                    await ShowGameDetailsAsync(refreshed).ConfigureAwait(true);
                }
            }
        }
        finally
        {
            view.SetBusy(false);
        }
    }

    private async Task SaveGameDetailsAsync(ZamanGames.App.Views.GameDetailsView view, GameCard card)
    {
        view.SetBusy(true);
        try
        {
            var db = App.Services.GetRequiredService<ZamanDbContext>();
            var result = await new GameMetadataService(db)
                .RenameAsync(view.GameId, view.TitleText)
                .ConfigureAwait(true);

            if (!result.Ok)
            {
                view.SetStatus(_localizer[result.MessageKey]);
                return;
            }

            await ShowLibraryAsync().ConfigureAwait(true);
        }
        finally
        {
            view.SetBusy(false);
        }
    }

    private async Task<GameCard?> FindCardAsync(Guid gameId)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var game = await db.Games
            .Include(g => g.ConsoleSystem)
            .Include(g => g.Artwork)
            .FirstOrDefaultAsync(g => g.Id == gameId)
            .ConfigureAwait(true);

        if (game is null)
        {
            return null;
        }

        return new GameCard(
            game.Id,
            game.Title,
            game.ConsoleSystem?.NameAr ?? string.Empty,
            game.Status == ZamanGames.Domain.Enums.GameStatus.MissingFile ? _localizer["library.missingFile"] : string.Empty,
            game.FilePath,
            game.Artwork.FirstOrDefault(a => a.IsPrimary && a.Kind == ZamanGames.Domain.Enums.ArtworkKind.Cover)?.Path);
    }

    /// <summary>
    /// Sets the page title and moves the rail marker onto the page being shown. One helper, called
    /// from every screen, so the marker cannot drift away from the screen the user is looking at.
    /// </summary>
    /// <summary>
    /// The scrolling facts for the page on screen: whether the content is taller than the window, and
    /// whether the last of it can actually be reached. A screen whose end cannot be reached is a bug
    /// that a picture of the top of it will never show.
    /// </summary>
    public string DescribePageScroll()
    {
        var rail = DescribeScroller(NavScroll, "rail");
        var content = FindScrollViewer(PageHost.Content as System.Windows.DependencyObject);
        return content is null ? rail + " content=none" : rail + " " + DescribeScroller(content, "content");
    }

    private static string DescribeScroller(System.Windows.Controls.ScrollViewer? scroller, string label)
    {
        if (scroller is null)
        {
            return label + "=none";
        }

        scroller.UpdateLayout();
        var overflow = scroller.ScrollableHeight;
        var reachedEnd = overflow <= 0.5;
        if (overflow > 0.5)
        {
            scroller.ScrollToEnd();
            scroller.UpdateLayout();
            reachedEnd = Math.Abs(scroller.VerticalOffset - scroller.ScrollableHeight) <= 1.0;
            scroller.ScrollToTop();
            scroller.UpdateLayout();
        }

        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            "{0}=extent{1:0}/viewport{2:0}/overflow{3:0}/reachedEnd{4}",
            label,
            scroller.ExtentHeight,
            scroller.ViewportHeight,
            overflow,
            reachedEnd);
    }

    private static System.Windows.Controls.ScrollViewer? FindScrollViewer(System.Windows.DependencyObject? root)
    {
        if (root is null)
        {
            return null;
        }

        if (root is System.Windows.Controls.ScrollViewer found)
        {
            return found;
        }

        var count = System.Windows.Media.VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = FindScrollViewer(System.Windows.Media.VisualTreeHelper.GetChild(root, i));
            if (child is not null)
            {
                return child;
            }
        }

        return null;
    }

    private void SetPageTitle(string key)
    {
        PageTitleText.Text = _localizer[key];
        SetActiveNav(key);
    }

    private void SetActiveNav(string key)
    {
        var items = new (string Key, System.Windows.Controls.TextBlock Item)[]
        {
            ("nav.home", NavHome),
            ("nav.library", NavLibrary),
            ("nav.favorites", NavFavorites),
            ("nav.recent", NavRecent),
            ("nav.consoles", NavConsoles),
            ("nav.arcade", NavArcade),
            ("nav.retro", NavRetro),
            ("nav.downloads", NavDownloads),
            ("nav.emulators", NavEmulators),
            ("nav.cores", NavCores),
            ("nav.controllerCenter", NavControllers),
            ("nav.saves", NavSaves),
            ("nav.settings", NavSettings),
            ("nav.about", NavAbout),
        };

        var accent = (System.Windows.Media.Brush)FindResource("AccentBrush");
        var normal = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        var controllerAliases = new[] { "nav.controllers" };

        foreach (var (itemKey, item) in items)
        {
            var active = string.Equals(itemKey, key, StringComparison.Ordinal) ||
                         (itemKey == "nav.controllerCenter" && controllerAliases.Contains(key));
            item.Foreground = active ? accent : normal;
            item.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
        }
    }

    private async void OnLibraryClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        await ShowLibraryAsync().ConfigureAwait(true);
    }

    private void OnHomeClicked(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        PageHost.Visibility = Visibility.Collapsed;
        PageHost.Content = null;
        DashboardPanel.Visibility = Visibility.Visible;
        SetPageTitle("nav.home");
    }

    private CancellationTokenSource? _scanCancellation;
    private long _lastScanTick;

    private void OnCancelScanClicked(object sender, RoutedEventArgs e) => _scanCancellation?.Cancel();

    private async void OnAddGamesClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog { Title = _localizer["library.addGames"] };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var scanner = App.Services.GetRequiredService<GameFileScanner>();
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var importer = new GameLibraryImporter(db);
        // The scanner enumerates a whole folder tree, so the counter is throttled to keep the
        // dispatcher free; without this a large folder floods the UI thread with updates.
        _lastScanTick = 0;
        var progress = new Progress<ScanProgress>(p =>
        {
            var now = Environment.TickCount64;
            if (_lastScanTick != 0 && now - _lastScanTick < 100)
            {
                return;
            }

            _lastScanTick = now;
            ScanProgressBar.Value = p.FilesSeen;
            ScanStatusText.Text = $"{_localizer["library.scanning"]}: {p.Candidates}";
        });

        _scanCancellation = new CancellationTokenSource();
        ScanProgressBar.Visibility = Visibility.Visible;
        ScanProgressBar.IsIndeterminate = true;
        ScanProgressBar.Value = 0;
        AddGamesButton.IsEnabled = false;
        CancelScanButton.Visibility = Visibility.Visible;

        try
        {
            // Both the scan and the import run off the UI thread: the scan walks the folder tree
            // synchronously and the import writes one row per file, so running them inline froze
            // the window (progress stopped, and the cancel button could not be clicked).
            var scan = await Task
                .Run(() => scanner.ScanAsync(new[] { dialog.FolderName }, progress, _scanCancellation.Token), _scanCancellation.Token)
                .ConfigureAwait(true);
            var summary = await Task.Run(() => importer.ImportAsync(scan)).ConfigureAwait(true);

            // The folder the user picked becomes a tracked root, so the storage screen always
            // reflects where the library actually lives. Already tracked is not an error.
            await new ZamanGames.Application.Storage.StorageLocationService(db)
                .AddAsync(dialog.FolderName)
                .ConfigureAwait(true);
            ScanStatusText.Text = string.Format(
                CultureInfo.InvariantCulture,
                _localizer["library.imported"],
                summary.Added,
                summary.Duplicates,
                summary.Unsupported);
            await RefreshAsync().ConfigureAwait(true);
        }
        catch (OperationCanceledException)
        {
            ScanStatusText.Text = _localizer["library.scanCancelled"];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanStatusText.Text = _localizer["library.scanFailed"];
        }
        finally
        {
            _scanCancellation?.Dispose();
            _scanCancellation = null;
            ScanProgressBar.Visibility = Visibility.Collapsed;
            ScanProgressBar.IsIndeterminate = false;
            AddGamesButton.IsEnabled = true;
            CancelScanButton.Visibility = Visibility.Collapsed;
        }
    }

    private async void OnLanguageClicked(object sender, RoutedEventArgs e)
    {
        _localizer = new Localizer(_localizer.RightToLeft ? AppLanguage.English : AppLanguage.Arabic);
        UiCulture.Apply(_localizer.Language);
        await _settings.SetLanguageAsync(_localizer.RightToLeft ? "ar" : "en").ConfigureAwait(true);
        PopulateThemeBox();
        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RefreshAsync()
    {
        _showingCores = false;
        FlowDirection = _localizer.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = _localizer["app.name"];
        BrandText.Text = _localizer["app.name"];
        BrandLatinText.Text = "ZamanGames";
        NavHome.Text = _localizer["nav.home"];
        NavLibrary.Text = _localizer["nav.library"];
        NavFavorites.Text = _localizer["nav.favorites"];
        NavRecent.Text = _localizer["nav.recent"];
        NavConsoles.Text = _localizer["nav.consoles"];
        NavArcade.Text = _localizer["nav.arcade"];
        NavRetro.Text = _localizer["nav.retro"];
        NavCores.Text = _localizer["nav.cores"];
        NavEmulators.Text = _localizer["nav.emulators"];
        NavDownloads.Text = _localizer["nav.downloads"];
        NavControllers.Text = _localizer["nav.controllers"];
        NavSaves.Text = _localizer["nav.saves"];
        NavSettings.Text = _localizer["nav.settings"];
        NavAbout.Text = _localizer["nav.about"];
        SetPageTitle("nav.home");
        SubtitleText.Text = _localizer["home.subtitle"];
        ThemeLabel.Text = _localizer["action.theme"];
        LanguageButton.Content = _localizer.RightToLeft ? "English" : "العربية";
        GamesLabel.Text = _localizer["card.games"];
        CoresLabel.Text = _localizer["card.cores"];
        DatabaseLabel.Text = _localizer["card.database"];
        NoEngineText.Text = _localizer["system.noEngine"];
        AddGamesButton.Content = _localizer["library.addGames"];
        CancelScanButton.Content = _localizer["library.cancelScan"];
        if (string.IsNullOrEmpty(ScanStatusText.Text))
        {
            ScanStatusText.Text = string.Empty;
        }

        var services = App.Services;
        var bootstrap = services.BootstrapResult
            ?? throw new InvalidOperationException("Database bootstrap did not run at startup.");

        DatabaseStateText.Text = bootstrap.Outcome switch
        {
            DatabaseBootstrapOutcome.Created => _localizer["db.created"],
            DatabaseBootstrapOutcome.Migrated => _localizer["db.migrated"],
            DatabaseBootstrapOutcome.AlreadyCurrent => _localizer["db.ready"],
            _ => _localizer["db.failed"],
        };

        var db = services.GetRequiredService<ZamanDbContext>();

        // The row of games under the counts. Without it the first screen was three numbers over a
        // large empty area, which reads as a program with nothing in it.
        var recent = await db.Games
            .Include(g => g.ConsoleSystem)
            .Include(g => g.Artwork)
            .OrderByDescending(g => g.LastPlayedAt ?? DateTimeOffset.MinValue)
            .ThenBy(g => g.Title)
            .Take(8)
            .ToListAsync()
            .ConfigureAwait(true);
        RecentTitle.Text = _localizer["home.recent"];
        RecentGames.ItemsSource = recent
            .Select(g => new ZamanGames.App.Views.GameCard(
                g.Id,
                g.Title,
                g.ConsoleSystem?.NameAr ?? g.ConsoleSystem?.NameEn ?? string.Empty,
                FilePath: g.FilePath,
                CoverPath: g.Artwork
                    .Where(a => a.Kind == ZamanGames.Domain.Enums.ArtworkKind.Cover)
                    .Select(a => a.Path)
                    .FirstOrDefault()))
            .ToList();
        RecentTitle.Visibility = recent.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        var games = await db.Games.CountAsync().ConfigureAwait(true);
        GamesCountText.Text = games.ToString(CultureInfo.InvariantCulture);

        var registry = services.GetRequiredService<ICoreRegistry>();
        // The card counts what is actually on the machine: cores found in the cores folder plus any
        // registered adapter. Counting the registry alone told a person with a working core that
        // they had none, because the only thing registered was a development adapter.
        var coresFolder = Path.Combine(AppPaths.DataRoot, "cores");
        var discovered = await new CoreDiscoveryService()
            .DiscoverAsync(coresFolder)
            .ConfigureAwait(true);
        var discoveredIds = discovered.Cores
            .Select(c => c.CoreId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var installedCoreCount = discoveredIds.Count
            + registry.Cores.Count(c => !discoveredIds.Contains(c.CoreId));
        CoresCountText.Text = installedCoreCount.ToString(CultureInfo.InvariantCulture);

        // The line under the counts used to say "no real engine is integrated yet" whatever the
        // machine held, which stopped being true the moment a core ran a game. It now speaks only
        // when the machine really has no core, and says what to do about it.
        NoEngineText.Visibility = registry.Cores.Count == 0 ? Visibility.Visible : Visibility.Collapsed;

        // The interface version and the data folder are for the About screen, not the first screen a
        // person sees: they were the only two lines left in a card that read like a developer console.
        FooterText.Text = $"{_localizer["footer.version"]} {Bidi.Isolate("0.1.0")}";
    }
}
