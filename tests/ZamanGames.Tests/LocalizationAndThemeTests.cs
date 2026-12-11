using System.Text.Json;
using ZamanGames.Localization;

namespace ZamanGames.Tests;

public sealed class LocalizationAndThemeTests
{
    [Fact]
    public void Every_key_exists_in_both_languages_and_arabic_is_default()
    {
        var arabic = new Localizer(AppLanguage.Arabic);
        var english = new Localizer(AppLanguage.English);

        Assert.True(arabic.RightToLeft);
        Assert.False(english.RightToLeft);
        Assert.Equal("ألعاب زمان", arabic["app.name"]);
        Assert.Equal("ZamanGames", english["app.name"]);

        foreach (var key in Localizer.AllKeys)
        {
            Assert.False(string.IsNullOrWhiteSpace(arabic[key]), $"Arabic text missing for '{key}'.");
            Assert.False(string.IsNullOrWhiteSpace(english[key]), $"English text missing for '{key}'.");
        }
    }

    [Fact]
    public void Missing_key_fails_loudly()
    {
        var localizer = new Localizer(AppLanguage.Arabic);
        Assert.Throws<KeyNotFoundException>(() => _ = localizer["does.not.exist"]);
    }

    [Fact]
    public void Latin_text_is_isolated_inside_an_arabic_sentence()
    {
        var isolated = Bidi.Isolate(@"C:\Games");

        // Direction marks, not isolate controls: the app's Arabic font draws the isolate characters
        // as guillemets, so they would put visible quotes around every file name on screen.
        Assert.StartsWith(Bidi.LeftToRightMark.ToString(), isolated, StringComparison.Ordinal);
        Assert.EndsWith(Bidi.LeftToRightMark.ToString(), isolated, StringComparison.Ordinal);
        Assert.DoesNotContain(Bidi.LeftToRightIsolate.ToString(), isolated, StringComparison.Ordinal);
        Assert.Contains(@"C:\Games", isolated, StringComparison.Ordinal);
        Assert.Equal(string.Empty, Bidi.Isolate(null));
    }

    [Fact]
    public void Generated_theme_dictionaries_match_the_design_tokens()
    {
        var root = FindRepositoryRoot();
        using var tokens = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "docs", "design", "tokens.json")));

        var themeCount = 0;
        foreach (var theme in tokens.RootElement.GetProperty("themes").EnumerateArray())
        {
            var id = theme.GetProperty("id").GetString()!;
            var file = Path.Combine(root, "src", "ZamanGames.App", "Themes", FileNameFor(id));
            Assert.True(File.Exists(file), $"Theme dictionary missing for '{id}': {file}");

            var xaml = File.ReadAllText(file);
            Assert.Contains($"<Color x:Key=\"BackgroundColor\">{theme.GetProperty("background").GetString()}</Color>", xaml, StringComparison.Ordinal);
            Assert.Contains($"<Color x:Key=\"PrimaryColor\">{theme.GetProperty("primary").GetString()}</Color>", xaml, StringComparison.Ordinal);
            Assert.Contains($"<Color x:Key=\"SecondaryColor\">{theme.GetProperty("secondary").GetString()}</Color>", xaml, StringComparison.Ordinal);
            Assert.Contains($"<Color x:Key=\"AccentColor\">{theme.GetProperty("accent").GetString()}</Color>", xaml, StringComparison.Ordinal);
            themeCount++;
        }

        Assert.Equal(6, themeCount);
    }

    /// <summary>Mirror of ThemeService.FileName: "retro-arcade" -> "RetroArcade.xaml".</summary>
    private static string FileNameFor(string id)
    {
        var parts = id.Split('-', StringSplitOptions.RemoveEmptyEntries)
            .Select(part => char.ToUpperInvariant(part[0]) + part[1..]);
        return string.Concat(parts) + ".xaml";
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "ZamanGames.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }
}

/// <summary>
/// Counted phrases: Arabic grammar does not put a number next to a plural noun the way English does.
/// </summary>
public sealed class CountedPhraseTests
{
    [Theory]
    [InlineData(0, "0 لعبة")]
    [InlineData(1, "لعبة واحدة")]
    [InlineData(2, "لعبتان")]
    [InlineData(3, "3 ألعاب")]
    [InlineData(10, "10 ألعاب")]
    [InlineData(11, "11 لعبة")]
    [InlineData(40, "40 لعبة")]
    public void Arabic_counts_follow_the_language_s_own_grammar(int count, string expected) =>
        Assert.Equal(expected, new ZamanGames.Localization.Localizer(ZamanGames.Localization.AppLanguage.Arabic).Count("games", count));

    [Theory]
    [InlineData(1, "جهاز واحد")]
    [InlineData(2, "جهازان")]
    [InlineData(4, "4 أجهزة")]
    [InlineData(15, "15 جهاز")]
    public void Arabic_console_counts_follow_the_same_rules(int count, string expected) =>
        Assert.Equal(expected, new ZamanGames.Localization.Localizer(ZamanGames.Localization.AppLanguage.Arabic).Count("consoles", count));

    [Theory]
    [InlineData(1, "1 game")]
    [InlineData(6, "6 games")]
    public void English_counts_use_the_english_plural(int count, string expected) =>
        Assert.Equal(expected, new ZamanGames.Localization.Localizer(ZamanGames.Localization.AppLanguage.English).Count("games", count));

    [Fact]
    public void An_unknown_counted_noun_is_refused_rather_than_silently_printed() =>
        Assert.Throws<KeyNotFoundException>(() =>
            new ZamanGames.Localization.Localizer(ZamanGames.Localization.AppLanguage.Arabic).Count("bananas", 1));
}
