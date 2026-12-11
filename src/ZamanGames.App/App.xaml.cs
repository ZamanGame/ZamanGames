using System.Windows;

namespace ZamanGames.App;

public partial class App : Application
{
    public static AppServices Services { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        Services = new AppServices();
        var result = Services.Bootstrap();

        base.OnStartup(e);

        if (!result.Usable)
        {
            MessageBox.Show(
                $"تعذر تجهيز قاعدة البيانات: {result.ErrorCode}\n{result.Detail}",
                "ألعاب زمان",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Services?.Dispose();
        base.OnExit(e);
    }
}
