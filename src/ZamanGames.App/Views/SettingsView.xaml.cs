using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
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

        // One button per theme rather than a drop-down: every theme is visible at once, and the
        // chosen one is marked, so the screen says which one is in force without opening anything.
        ThemeLabel.Text = localizer["settings.theme"];
        ThemePanel.Children.Clear();
        foreach (var theme in themes.Themes)
        {
            var isCurrent = string.Equals(theme.Id, currentThemeId, StringComparison.OrdinalIgnoreCase);
            var button = new Button
            {
                Content = theme.DisplayName(localizer.RightToLeft),
                Height = 32,
                MinWidth = 120,
                Margin = new Thickness(0, 0, 8, 8),
                FontSize = 13,
                Padding = new Thickness(12, 0, 12, 0),
                Tag = theme.Id,
            };

            if (isCurrent)
            {
                button.FontWeight = FontWeights.Bold;
                button.BorderBrush = (Brush)FindResource("AccentBrush");
                button.BorderThickness = new Thickness(2);
            }

            var id = theme.Id;
            button.Click += (_, _) => switchTheme(id);
            ThemePanel.Children.Add(button);
        }

        DataLabel.Text = localizer["settings.data"];
        // The path itself stays Latin and left-to-right so it can be read and copied as a path, while
        // the line sits where the rest of the column sits.
        DataPathText.FlowDirection = FlowDirection.LeftToRight;
        DataPathText.Text = dataRoot;
        StorageButton.Content = localizer["nav.storage"];
        StorageButton.Click += (_, _) => openStorage();

        LaunchLabel.Text = localizer["settings.launch"];
        LaunchText.Text = localizer["settings.launchText"];
    }
}
