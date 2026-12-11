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

        Assert.StartsWith(Bidi.LeftToRightIsolate.ToString(), isolated, StringComparison.Ordinal);
        Assert.EndsWith(Bidi.PopDirectionalIsolate.ToString(), isolated, StringComparison.Ordinal);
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
