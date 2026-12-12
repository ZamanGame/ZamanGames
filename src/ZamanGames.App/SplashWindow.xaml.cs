using System.Windows;
using ZamanGames.Localization;

namespace ZamanGames.App;

/// <summary>
/// First paint: the brand and one honest line about what the program is doing. It exists because the
/// database is prepared before the window can show real data, and a program that shows nothing while
/// it works looks like a program that did not start.
/// </summary>
public partial class SplashWindow : Window
{
    private readonly Localizer _localizer = new(AppLanguage.Arabic);

    public SplashWindow()
    {
        InitializeComponent();
        FlowDirection = _localizer.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        BrandText.Text = _localizer["app.name"];
        BrandLatinText.Text = "ZamanGames";
        StatusText.Text = _localizer["splash.preparing"];

    }

    /// <summary>The line the window is showing, for a check that cannot read pixels.</summary>
    public string StatusLine() => StatusText.Text;

    /// <summary>Replaces the one line and lets the window paint before the next step blocks it.</summary>
    public void SayKey(string key)
    {
        StatusText.Text = _localizer[key];
        Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Render);
    }
}
