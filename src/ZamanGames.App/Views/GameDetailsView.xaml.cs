using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;

namespace ZamanGames.App.Views;

/// <summary>
/// Details panel for one library record: rename it and choose its cover. The panel only raises
/// events; the shell owns the services and the database.
/// </summary>
public partial class GameDetailsView : UserControl
{
    public event EventHandler? SaveRequested;
    public event EventHandler? CancelRequested;
    public event EventHandler? PickArtworkRequested;

    /// <summary>Raised when the player asks to run this game. The window decides whether it can.</summary>
    public event EventHandler? PlayRequested;

    public GameDetailsView()
    {
        InitializeComponent();
    }

    public Guid GameId { get; private set; }

    public string TitleText => TitleBox.Text;

    public void Load(
        Guid gameId,
        string title,
        string consoleName,
        string filePath,
        string? coverPath,
        string detailsTitle,
        string titleFieldLabel,
        string pathLabelFormat,
        string noCoverText,
        string pickArtworkText,
        string saveText,
        string cancelText,
        string historyTitle = "",
        string historyEmptyText = "",
        IReadOnlyList<string>? historyLines = null)
    {
        GameId = gameId;
        TitleBox.Text = title;
        DetailsTitle.Text = detailsTitle;
        TitleFieldLabel.Text = titleFieldLabel;
        ConsoleLabel.Text = consoleName;
        PathLabel.Text = string.Format(System.Globalization.CultureInfo.InvariantCulture, pathLabelFormat, filePath);
        NoCoverText.Text = noCoverText;
        PickArtworkButton.Content = pickArtworkText;
        SaveButton.Content = saveText;
        CancelButton.Content = cancelText;
        EditStatusText.Text = string.Empty;
        HistoryTitle.Text = historyTitle;
        HistoryEmptyText.Text = historyEmptyText;
        var lines = historyLines ?? Array.Empty<string>();
        HistoryList.ItemsSource = lines;
        HistoryList.Visibility = lines.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        HistoryEmptyText.Visibility = lines.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        ShowCover(coverPath);
    }

    /// <summary>Labels the play button; a game with no core still shows the button and says why not.</summary>
    public void SetPlayLabel(string text) => PlayButton.Content = text;

    private void OnPlayClicked(object sender, System.Windows.RoutedEventArgs e) =>
        PlayRequested?.Invoke(this, EventArgs.Empty);

    public void SetStatus(string text) => EditStatusText.Text = text;

    public void SetBusy(bool busy)
    {
        SaveButton.IsEnabled = !busy;
        PickArtworkButton.IsEnabled = !busy;
    }

    private void ShowCover(string? coverPath)
    {
        if (string.IsNullOrEmpty(coverPath) || !System.IO.File.Exists(coverPath))
        {
            CoverImage.Source = null;
            CoverImage.Visibility = Visibility.Collapsed;
            NoCoverText.Visibility = Visibility.Visible;
            return;
        }

        try
        {
            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(coverPath!, UriKind.Absolute);
            bitmap.EndInit();
            CoverImage.Source = bitmap;
            CoverImage.Visibility = Visibility.Visible;
            NoCoverText.Visibility = Visibility.Collapsed;
        }
        catch (Exception)
        {
            CoverImage.Source = null;
            CoverImage.Visibility = Visibility.Collapsed;
            NoCoverText.Visibility = Visibility.Visible;
        }
    }

    private void OnSaveClicked(object sender, RoutedEventArgs e) => SaveRequested?.Invoke(this, EventArgs.Empty);

    private void OnCancelClicked(object sender, RoutedEventArgs e) => CancelRequested?.Invoke(this, EventArgs.Empty);

    private void OnPickArtworkClicked(object sender, RoutedEventArgs e) => PickArtworkRequested?.Invoke(this, EventArgs.Empty);
}
