using System.Text.Json;
using System.Windows;

namespace ZamanGames.App.Theming;

public sealed record ThemeInfo(string Id, string NameAr, string NameEn)
{
    /// <summary>Mirror of scripts/generate-themes.py: "retro-arcade" becomes "RetroArcade.xaml".</summary>
    public string FileName
    {
        get
        {
            var parts = Id.Split('-', StringSplitOptions.RemoveEmptyEntries)
                .Select(part => char.ToUpperInvariant(part[0]) + part[1..]);
            return string.Concat(parts) + ".xaml";
        }
    }

    public string DisplayName(bool arabic) => arabic ? NameAr : NameEn;
}

/// <summary>
/// Swaps theme resource dictionaries at runtime. Colours come from
/// docs/design/tokens.json (embedded), and the dictionaries are generated from it, so a
/// theme cannot drift from the design tokens.
/// </summary>
public sealed class ThemeService
{
    private readonly ResourceDictionary _applicationResources;
    private ResourceDictionary? _current;

    public ThemeService(ResourceDictionary applicationResources)
    {
        _applicationResources = applicationResources ?? throw new ArgumentNullException(nameof(applicationResources));
        Themes = LoadThemes();
    }

    public IReadOnlyList<ThemeInfo> Themes { get; }

    public string CurrentThemeId { get; private set; } = "cyber-gaming";

    public void Apply(string themeId)
    {
        var theme = Themes.FirstOrDefault(t => string.Equals(t.Id, themeId, StringComparison.OrdinalIgnoreCase))
            ?? Themes[0];

        var dictionary = new ResourceDictionary
        {
            Source = new Uri($"Themes/{theme.FileName}", UriKind.Relative),
        };

        var merged = _applicationResources.MergedDictionaries;
        if (_current is not null)
        {
            merged.Remove(_current);
        }

        merged.Add(dictionary);
        _current = dictionary;
        CurrentThemeId = theme.Id;
    }

    private static IReadOnlyList<ThemeInfo> LoadThemes()
    {
        using var stream = typeof(ThemeService).Assembly.GetManifestResourceStream("ZamanGames.App.tokens.json")
            ?? throw new InvalidOperationException("Embedded design tokens are missing.");
        using var document = JsonDocument.Parse(stream);

        var themes = new List<ThemeInfo>();
        foreach (var element in document.RootElement.GetProperty("themes").EnumerateArray())
        {
            themes.Add(new ThemeInfo(
                element.GetProperty("id").GetString()!,
                element.GetProperty("name").GetProperty("ar").GetString()!,
                element.GetProperty("name").GetProperty("en").GetString()!));
        }

        return themes;
    }
}
