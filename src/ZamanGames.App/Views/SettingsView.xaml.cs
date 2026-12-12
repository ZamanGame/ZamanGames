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

    /// <summary>Raised when the user asks to move one of the data folders; the window owns the dialog.</summary>
    public event EventHandler<ZamanGames.Application.Storage.DataPathKind>? PathChangeRequested;

    public void Load(
        Localizer localizer,
        ThemeService themes,
        string currentThemeId,
        IReadOnlyList<ZamanGames.Application.Storage.DataPathInfo> dataPaths,
        string? pathStatus,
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
        DataHintText.Text = localizer["settings.dataHint"];

        // One row per folder, each with the path it is actually using right now and a button that
        // moves it. The count next to it is what the app sees in that folder, so an empty folder is
        // visible as empty instead of being assumed fine.
        PathPanel.Children.Clear();
        foreach (var row in dataPaths)
        {
            var line = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            // In a right-to-left grid the first column is the right-hand one, so the button sits at the
            // edge the eye starts from and the path reads away from it.
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            // Alignment is read through FlowDirection: in a right-to-left layout "Right" is the end
            // edge, which is the physical left. These two values put the block on the side the eye
            // reads from without depending on that mirroring.
            var far = localizer.RightToLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            var farText = localizer.RightToLeft ? TextAlignment.Left : TextAlignment.Right;
            var text = new StackPanel { HorizontalAlignment = far };
            text.Children.Add(new TextBlock
            {
                Text = localizer[KindKey(row.Kind)],
                FontSize = 13,
                HorizontalAlignment = far,
                TextAlignment = farText,
                Foreground = (Brush)FindResource("TextPrimaryBrush"),
            });
            text.Children.Add(new TextBlock
            {
                Text = row.CurrentPath,
                FontSize = 11,
                HorizontalAlignment = far,
                FlowDirection = FlowDirection.LeftToRight,
                TextAlignment = TextAlignment.Right,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap,
            });
            text.Children.Add(new TextBlock
            {
                Text = string.Format(
                    System.Globalization.CultureInfo.CurrentCulture,
                    localizer["settings.pathEntries"],
                    row.EntryCount,
                    row.IsOverridden ? localizer["settings.pathCustom"] : localizer["settings.pathDefault"]),
                FontSize = 11,
                HorizontalAlignment = far,
                TextAlignment = farText,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
            });

            var button = new Button
            {
                // A TextBlock rather than a string: the themed button template trims a plain string and
                // "تغيير" came out as an ellipsis.
                Content = new TextBlock { Text = localizer["settings.pathChange"], TextAlignment = TextAlignment.Center },
                Width = 128,
                Height = 30,
                Padding = new Thickness(8, 0, 8, 0),
                Margin = new Thickness(10, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                FontSize = 12,
            };
            var kind = row.Kind;
            button.Click += (_, _) => PathChangeRequested?.Invoke(this, kind);

            Grid.SetColumn(button, 0);
            Grid.SetColumn(text, 1);
            line.Children.Add(text);
            line.Children.Add(button);
            PathPanel.Children.Add(line);
        }

        if (!string.IsNullOrWhiteSpace(pathStatus))
        {
            PathStatusText.Text = pathStatus!;
            PathStatusText.Visibility = Visibility.Visible;
        }

        StorageButton.Content = new TextBlock { Text = localizer["nav.storage"], TextAlignment = TextAlignment.Center };
        StorageButton.Click += (_, _) => openStorage();

        LaunchLabel.Text = localizer["settings.launch"];
        LaunchText.Text = localizer["settings.launchText"];
    }

    private static string KindKey(ZamanGames.Application.Storage.DataPathKind kind) => kind switch
    {
        ZamanGames.Application.Storage.DataPathKind.Cores => "settings.pathCores",
        ZamanGames.Application.Storage.DataPathKind.System => "settings.pathSystem",
        _ => "settings.pathBackups",
    };
}
