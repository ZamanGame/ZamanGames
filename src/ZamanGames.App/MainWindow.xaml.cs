using System.IO;
using System.Windows;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ZamanGames.Core.Contracts;
using ZamanGames.Database;

namespace ZamanGames.App;

/// <summary>
/// Phase 1 shell. It shows only real state: database outcome, library counts and the
/// registered cores. Navigation entries for later phases are inert on purpose.
/// </summary>
public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        var services = App.Services;
        var bootstrap = services.BootstrapResult
            ?? throw new InvalidOperationException("Database bootstrap did not run at startup.");

        DatabaseStateText.Text = bootstrap.Outcome switch
        {
            Infrastructure.DatabaseBootstrapOutcome.Created => "اتعملت جديدة",
            Infrastructure.DatabaseBootstrapOutcome.Migrated => "اتحدّثت",
            Infrastructure.DatabaseBootstrapOutcome.AlreadyCurrent => "جاهزة",
            _ => "مشكلة: " + bootstrap.ErrorCode,
        };

        var db = services.GetRequiredService<ZamanDbContext>();
        GamesCountText.Text = (await db.Games.CountAsync().ConfigureAwait(true)).ToString(System.Globalization.CultureInfo.InvariantCulture);

        var registry = services.GetRequiredService<ICoreRegistry>();
        CoresCountText.Text = registry.Cores.Count.ToString(System.Globalization.CultureInfo.InvariantCulture);

        // Latin identifiers are wrapped in Unicode isolate marks so Arabic and Latin
        // text keep the right order inside one RTL line.
        const string Lri = "\u2066";
        const string Pdi = "\u2069";

        HealthText.Text = $"Zaman Core API v{CoreContract.Version} — الكورات: {string.Join("، ", registry.Cores.Select(c => c.DisplayName))}";
        DataPathText.Text = $"بيانات المستخدم: {Lri}{AppPaths.DataRoot}{Pdi}";
        FooterText.Text = $"النسخة 0.1.0 — السجل: {Lri}{Path.Combine(AppPaths.DataRoot, "logs")}{Pdi}";
    }
}
