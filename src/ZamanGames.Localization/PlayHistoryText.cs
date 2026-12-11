using System.Globalization;

namespace ZamanGames.Localization;

/// <summary>
/// The two facts a play history line carries, said the way a person reads them: a duration in the
/// unit that fits it (seven seconds is not "0 minutes"), and a date written day-month-year with a
/// twelve-hour clock. A session of seven seconds shown as "0 minutes" is worse than no number.
/// </summary>
public static class PlayHistoryText
{
    private static readonly string[] ArabicMonths =
    {
        "يناير", "فبراير", "مارس", "أبريل", "مايو", "يونيو",
        "يوليو", "أغسطس", "سبتمبر", "أكتوبر", "نوفمبر", "ديسمبر",
    };

    /// <summary>How long a session lasted, in the largest unit that still says something.</summary>
    public static string Duration(Localizer localizer, int seconds)
    {
        ArgumentNullException.ThrowIfNull(localizer);

        if (seconds < 60)
        {
            return localizer.Count("seconds", seconds);
        }

        if (seconds < 3600)
        {
            var minutes = seconds / 60;
            var rest = seconds % 60;
            var text = localizer.Count("minutes", minutes);
            return rest == 0 ? text : Join(localizer, text, localizer.Count("seconds", rest));
        }

        var hours = seconds / 3600;
        var leftover = (seconds % 3600) / 60;
        var hoursText = localizer.Count("hours", hours);
        return leftover == 0 ? hoursText : Join(localizer, hoursText, localizer.Count("minutes", leftover));
    }

    /// <summary>When a session started, as a reader in Egypt writes a date.</summary>
    public static string When(Localizer localizer, DateTimeOffset local)
    {
        ArgumentNullException.ThrowIfNull(localizer);

        if (localizer.Language != AppLanguage.Arabic)
        {
            return local.ToString("g", CultureInfo.CurrentCulture);
        }

        var hour = local.Hour % 12;
        if (hour == 0)
        {
            hour = 12;
        }

        var suffix = local.Hour < 12 ? "ص" : "م";
        return string.Format(
            CultureInfo.CurrentCulture,
            "{0} {1} {2}، {3}:{4:00} {5}",
            local.Day,
            ArabicMonths[local.Month - 1],
            local.Year,
            hour,
            local.Minute,
            suffix);
    }

    private static string Join(Localizer localizer, string first, string second) =>
        localizer.Language == AppLanguage.Arabic ? $"{first} و{second}" : $"{first} and {second}";
}
