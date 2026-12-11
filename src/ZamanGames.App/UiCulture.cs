using System.Globalization;
using System.Threading;
using ZamanGames.Localization;

namespace ZamanGames.App;

/// <summary>
/// The culture the screens format numbers and dates with. Arabic screens show Arabic-Indic digits,
/// so one screen cannot end up with "5" while the rest of the app is Arabic.
/// </summary>
public static class UiCulture
{
    public static void Apply(AppLanguage language)
    {
        var culture = new CultureInfo(language == AppLanguage.Arabic ? "ar-EG" : "en-US");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        Thread.CurrentThread.CurrentCulture = culture;
        Thread.CurrentThread.CurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }
}
