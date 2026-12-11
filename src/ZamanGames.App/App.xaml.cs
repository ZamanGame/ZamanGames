using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ZamanGames.Infrastructure;

namespace ZamanGames.App;

public partial class App : System.Windows.Application
{
    public static AppServices Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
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
