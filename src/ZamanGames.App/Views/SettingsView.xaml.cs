using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.App.Theming;
using ZamanGames.Localization;

namespace ZamanGames.App.Views;

/// <summary>
/// Settings: the choices that exist today, each one wired to something that actually changes. No
/// control here is decorative - a switch that does nothing would be a lie told by the interface.
/// </summary>
public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }

    public void Load(
        Localizer localizer,
        ThemeService themes,
        string currentThemeId,
        string dataRoot,
        Action switchLanguage,
        Action<string> switchTheme,
        Action openStorage)
    {
        TitleText.Text = localizer["nav.settings"];
        SummaryText.Text = localizer["settings.summary"];

        LanguageLabel.Text = localizer["settings.language"];
        ArabicButton.Content = "العربية";
        EnglishButton.Content = "English";
        ArabicButton.Click += (_, _) => switchLanguage();
        EnglishButton.Click += (_, _) => switchLanguage();

        ThemeLabel.Text = localizer["settings.theme"];
        foreach (var theme in themes.Themes)
        {
            ThemeBox.Items.Add(theme.DisplayName(localizer.RightToLeft));
        }

        var index = themes.Themes.ToList().FindIndex(t => string.Equals(t.Id, currentThemeId, StringComparison.OrdinalIgnoreCase));
        ThemeBox.SelectedIndex = index >= 0 ? index : 0;
        ThemeBox.SelectionChanged += (_, _) =>
        {
            if (ThemeBox.SelectedIndex >= 0 && ThemeBox.SelectedIndex < themes.Themes.Count)
            {
                switchTheme(themes.Themes[ThemeBox.SelectedIndex].Id);
            }
        };

        DataLabel.Text = localizer["settings.data"];
        DataPathText.Text = dataRoot;
        StorageButton.Content = localizer["nav.storage"];
        StorageButton.Click += (_, _) => openStorage();

        LaunchLabel.Text = localizer["settings.launch"];
        LaunchText.Text = localizer["settings.launchText"];
    }
}
