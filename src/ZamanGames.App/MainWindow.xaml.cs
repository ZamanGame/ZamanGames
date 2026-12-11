using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using ZamanGames.App.Theming;
using ZamanGames.App.Views;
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
    private bool _suppressThemeEvent;

    public MainWindow()
    {
        InitializeComponent();
        _themes = new ThemeService(System.Windows.Application.Current.Resources);
        _settings = App.Services.GetRequiredService<SettingsStore>();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var (language, _) = await _settings.GetLanguageAsync().ConfigureAwait(true);
        _localizer = new Localizer(string.Equals(language, "en", StringComparison.OrdinalIgnoreCase)
            ? AppLanguage.English
            : AppLanguage.Arabic);

        var theme = await _settings.GetThemeAsync().ConfigureAwait(true);
        ApplyTheme(theme, persist: false);
        PopulateThemeBox();

        await RefreshAsync().ConfigureAwait(true);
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
            var report = await new LibraryHealthService(db).CheckAsync().ConfigureAwait(true);
            await ShowLibraryAsync(string.Format(
                CultureInfo.InvariantCulture, _localizer["library.checkedFiles"], report.Checked, report.Missing)).ConfigureAwait(true);
        }
        finally
        {
            view.SetCheckBusy(false);
        }
    }

    private async Task ShowLibraryAsync(string? checkStatus = null)
    {
        var db = App.Services.GetRequiredService<ZamanDbContext>();
        var rows = await db.Games
            .Include(g => g.ConsoleSystem)
            .OrderBy(g => g.Title)
            .Select(g => new GameCard(
                g.Title,
                g.ConsoleSystem!.NameAr,
                g.Status == ZamanGames.Domain.Enums.GameStatus.MissingFile ? _localizer["library.missingFile"] : string.Empty))
            .ToListAsync()
            .ConfigureAwait(true);

        var consoles = rows.Select(r => r.ConsoleName).Distinct().OrderBy(n => n).ToList();
        var view = new GameLibraryView();
        view.Load(
            rows,
            consoles,
            _localizer["nav.library"],
            _localizer["library.empty"],
            new[] { _localizer["library.sortTitleAsc"], _localizer["library.sortTitleDesc"], _localizer["library.sortConsole"] },
            _localizer["library.checkFiles"],
            _localizer["library.searchPlaceholder"]);
        view.CheckFilesRequested += async (_, _) => await RunFileCheckAsync(view).ConfigureAwait(true);
        if (!string.IsNullOrEmpty(checkStatus))
        {
            view.SetCheckStatus(checkStatus!);
        }
        PageHost.Content = view;
        PageHost.Visibility = Visibility.Visible;
        DashboardPanel.Visibility = Visibility.Collapsed;
        PageTitleText.Text = _localizer["nav.library"];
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
        PageTitleText.Text = _localizer["nav.home"];
    }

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
        var progress = new Progress<ScanProgress>(p =>
        {
            ScanProgressBar.Value = p.FilesSeen;
            ScanStatusText.Text = $"{_localizer["library.scanning"]}: {p.Candidates}";
        });

        ScanProgressBar.Visibility = Visibility.Visible;
        ScanProgressBar.Value = 0;
        AddGamesButton.IsEnabled = false;

        try
        {
            var scan = await scanner.ScanAsync(new[] { dialog.FolderName }, progress).ConfigureAwait(true);
            var summary = await importer.ImportAsync(scan).ConfigureAwait(true);
            ScanStatusText.Text = string.Format(
                CultureInfo.InvariantCulture,
                _localizer["library.imported"],
                summary.Added,
                summary.Duplicates,
                summary.Unsupported);
            await RefreshAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            ScanStatusText.Text = _localizer["library.scanFailed"];
        }
        finally
        {
            ScanProgressBar.Visibility = Visibility.Collapsed;
            AddGamesButton.IsEnabled = true;
        }
    }

    private async void OnLanguageClicked(object sender, RoutedEventArgs e)
    {
        _localizer = new Localizer(_localizer.RightToLeft ? AppLanguage.English : AppLanguage.Arabic);
        await _settings.SetLanguageAsync(_localizer.RightToLeft ? "ar" : "en").ConfigureAwait(true);
        PopulateThemeBox();
        await RefreshAsync().ConfigureAwait(true);
    }

    private async Task RefreshAsync()
    {
        FlowDirection = _localizer.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        Title = _localizer["app.name"];
        BrandText.Text = _localizer["app.name"];
        BrandLatinText.Text = "ZamanGames";
        NavHome.Text = _localizer["nav.home"];
        NavLibrary.Text = _localizer["nav.library"];
        NavConsoles.Text = _localizer["nav.consoles"];
        NavCores.Text = _localizer["nav.cores"];
        NavControllers.Text = _localizer["nav.controllers"];
        NavSaves.Text = _localizer["nav.saves"];
        NavSettings.Text = _localizer["nav.settings"];
        PageTitleText.Text = _localizer["nav.home"];
        SubtitleText.Text = _localizer["home.subtitle"];
        ThemeLabel.Text = _localizer["action.theme"];
        LanguageButton.Content = _localizer.RightToLeft ? "English" : "العربية";
        GamesLabel.Text = _localizer["card.games"];
        CoresLabel.Text = _localizer["card.cores"];
        DatabaseLabel.Text = _localizer["card.database"];
        SystemStateTitle.Text = _localizer["system.state"];
        NoEngineText.Text = _localizer["system.noEngine"];
        AddGamesButton.Content = _localizer["library.addGames"];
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
        var games = await db.Games.CountAsync().ConfigureAwait(true);
        GamesCountText.Text = games.ToString(CultureInfo.InvariantCulture);

        var registry = services.GetRequiredService<ICoreRegistry>();
        CoresCountText.Text = registry.Cores.Count.ToString(CultureInfo.InvariantCulture);

        var coreNames = string.Join("، ", registry.Cores.Select(c => c.DisplayName));
        CoreApiText.Text = _localizer.RightToLeft
            ? $"{_localizer["system.coreApi"]} {Bidi.Isolate("v" + CoreContract.Version)} — {_localizer["system.cores"]}: {Bidi.Isolate(coreNames)}"
            : $"{_localizer["system.coreApi"]} v{CoreContract.Version} - {_localizer["system.cores"]}: {coreNames}";
        DataPathText.Text = $"{_localizer["system.dataRoot"]}: {Bidi.Isolate(AppPaths.DataRoot)}";
        FooterText.Text = $"{_localizer["footer.version"]} {Bidi.Isolate("0.1.0")} — {_localizer["footer.log"]}: "
            + Bidi.Isolate(Path.Combine(AppPaths.DataRoot, "logs"));
    }
}
