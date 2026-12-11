using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;
using ZamanGames.App.Theming;
using ZamanGames.Localization;

namespace ZamanGames.App;

/// <summary>
/// First-run setup: language, theme, games folder. Every choice is applied immediately and
/// persisted by the caller, so the wizard never leaves the app in a half-configured state.
/// </summary>
public partial class FirstRunWindow : Window
{
    private readonly ThemeService _themes;
    private readonly Localizer _arabic = new(AppLanguage.Arabic);
    private readonly Localizer _english = new(AppLanguage.English);
    private int _step = 1;

    public FirstRunWindow(ThemeService themes)
    {
        InitializeComponent();
        _themes = themes;

        foreach (var theme in _themes.Themes)
        {
            ThemeListBox.Items.Add(new ThemeChoice(theme, _themes.CurrentThemeId == theme.Id));
        }

        ThemeListBox.DisplayMemberPath = nameof(ThemeChoice.Display);
        ThemeListBox.SelectedIndex = Math.Max(0, _themes.Themes.ToList().FindIndex(t => t.Id == _themes.CurrentThemeId));
        GamesPathBox.Text = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ZamanGames", "Games");

        Loaded += (_, _) => Render();
    }

    /// <summary>"ar" or "en".</summary>
    public string SelectedLanguage { get; private set; } = "ar";

    /// <summary>Theme id chosen in step 2.</summary>
    public string SelectedThemeId { get; private set; } = "cyber-gaming";

    /// <summary>Root folder for game files.</summary>
    public string GamesRootPath { get; private set; } = string.Empty;

    /// <summary>True only when the user finished the wizard.</summary>
    public bool Completed { get; private set; }

    private Localizer Localizer => SelectedLanguage == "en" ? _english : _arabic;

    private void Render()
    {
        FlowDirection = Localizer.RightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        StepTitleText.Text = Localizer[$"firstrun.step{_step}.title"];
        StepHintText.Text = Localizer[$"firstrun.step{_step}.hint"];
        BackButton.Content = Localizer["firstrun.back"];
        NextButton.Content = Localizer["firstrun.next"];
        FinishButton.Content = Localizer["firstrun.finish"];
        ArabicRadio.Content = _arabic["firstrun.language.arabic"];
        EnglishRadio.Content = _english["firstrun.language.english"];
        GamesRootLabel.Text = Localizer["firstrun.gamesRoot"];
        BrowseButton.Content = Localizer["firstrun.browse"];
        ArabicRadio.IsChecked = SelectedLanguage == "ar";
        EnglishRadio.IsChecked = SelectedLanguage == "en";

        Step1Panel.Visibility = _step == 1 ? Visibility.Visible : Visibility.Collapsed;
        Step2Panel.Visibility = _step == 2 ? Visibility.Visible : Visibility.Collapsed;
        Step3Panel.Visibility = _step == 3 ? Visibility.Visible : Visibility.Collapsed;
        Step4Panel.Visibility = _step == 4 ? Visibility.Visible : Visibility.Collapsed;

        var accent = (Brush)FindResource("AccentBrush");
        var muted = (Brush)FindResource("TextSecondaryBrush");
        var dots = new[] { Step1Dot, Step2Dot, Step3Dot, Step4Dot };
        for (var i = 0; i < dots.Length; i++)
        {
            dots[i].Fill = i + 1 == _step ? accent : muted;
        }

        BackButton.IsEnabled = _step > 1;
        NextButton.Visibility = _step < 4 ? Visibility.Visible : Visibility.Collapsed;
        FinishButton.Visibility = _step == 4 ? Visibility.Visible : Visibility.Collapsed;

        if (_step == 2 && ThemeListBox.SelectedItem is ThemeChoice choice)
        {
            _themes.Apply(choice.Id);
            SelectedThemeId = choice.Id;
        }

        if (_step == 4)
        {
            SummaryText.Text = string.Format(
                CultureInfo.InvariantCulture,
                Localizer["firstrun.summary"],
                Localizer["firstrun.language." + (SelectedLanguage == "ar" ? "arabic" : "english")],
                SelectedThemeId,
                GamesRootPath);
        }
    }

    private void OnNextClicked(object sender, RoutedEventArgs e)
    {
        if (_step == 1)
        {
            SelectedLanguage = EnglishRadio.IsChecked == true ? "en" : "ar";
        }

        if (_step == 2 && ThemeListBox.SelectedItem is ThemeChoice choice)
        {
            SelectedThemeId = choice.Id;
            _themes.Apply(choice.Id);
        }

        if (_step == 3)
        {
            GamesRootPath = GamesPathBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(GamesRootPath))
            {
                GamesPathBox.Text = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "ZamanGames", "Games");
                GamesRootPath = GamesPathBox.Text;
            }
        }

        if (_step < 4)
        {
            _step++;
            Render();
        }
    }

    private void OnBackClicked(object sender, RoutedEventArgs e)
    {
        if (_step > 1)
        {
            _step--;
            Render();
        }
    }

    private void OnBrowseClicked(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Localizer["firstrun.gamesRoot"],
            InitialDirectory = Directory.Exists(GamesPathBox.Text) ? GamesPathBox.Text : null,
        };

        if (dialog.ShowDialog(this) == true)
        {
            GamesPathBox.Text = dialog.FolderName;
        }
    }

    private void OnFinishClicked(object sender, RoutedEventArgs e)
    {
        SelectedLanguage = EnglishRadio.IsChecked == true ? "en" : "ar";
        if (ThemeListBox.SelectedItem is ThemeChoice choice)
        {
            SelectedThemeId = choice.Id;
        }

        GamesRootPath = GamesPathBox.Text.Trim();
        Completed = true;
        Close();
    }

    private sealed record ThemeChoice(ThemeInfo Theme, bool IsCurrent)
    {
        public string Id => Theme.Id;

        public string Display => Theme.DisplayName(false);
    }
}
