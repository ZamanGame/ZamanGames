using ZamanGames.Localization;

namespace ZamanGames.Tests;

/// <summary>
/// The owner read "0 دقيقة" next to a seven-second session and "12/11/2026" on a screen for Egyptian
/// readers. Both are covered here so the wording cannot drift back.
/// </summary>
public sealed class PlayHistoryTextTests
{
    private static readonly Localizer Arabic = new(AppLanguage.Arabic);
    private static readonly Localizer English = new(AppLanguage.English);

    [Fact]
    public void DurationUnderAMinuteIsCountedInSeconds()
    {
        Assert.Equal("7 ثواني", PlayHistoryText.Duration(Arabic, 7));
        Assert.Equal("ثانية واحدة", PlayHistoryText.Duration(Arabic, 1));
        Assert.Equal("ثانيتان", PlayHistoryText.Duration(Arabic, 2));
    }

    [Fact]
    public void DurationInMinutesKeepsTheSecondsThatAreLeft()
    {
        Assert.Equal("6 دقائق و10 ثواني", PlayHistoryText.Duration(Arabic, 370));
        Assert.Equal("دقيقتان", PlayHistoryText.Duration(Arabic, 120));
    }

    [Fact]
    public void DurationPastAnHourIsCountedInHours()
    {
        Assert.Equal("ساعتان", PlayHistoryText.Duration(Arabic, 7200));
        Assert.Equal("3 ساعات و5 دقائق", PlayHistoryText.Duration(Arabic, 3 * 3600 + 5 * 60));
    }

    [Fact]
    public void DateIsDayMonthYearWithATwelveHourClock()
    {
        var when = new DateTimeOffset(2026, 12, 11, 22, 58, 0, TimeSpan.FromHours(2));

        Assert.Equal("11 ديسمبر 2026، 10:58 م", PlayHistoryText.When(Arabic, when));
        Assert.Equal("11 ديسمبر 2026، 12:05 ص", PlayHistoryText.When(Arabic, new DateTimeOffset(2026, 12, 11, 0, 5, 0, TimeSpan.FromHours(2))));
    }

    [Fact]
    public void EnglishKeepsItsOwnUnitsAndDate()
    {
        Assert.Equal("7 seconds", PlayHistoryText.Duration(English, 7));
        Assert.Equal("6 minutes and 10 seconds", PlayHistoryText.Duration(English, 370));
    }
}
