using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace ZamanGames.App.Views;

/// <summary>
/// Game library screen. Phase 3 wires the search box, the console filter, the sort order and the
/// scan progress bar to the library service; the layout is final.
/// </summary>
public partial class GameLibraryView : UserControl
{
    private readonly ObservableCollection<GameCard> _all = new();
    private readonly ObservableCollection<GameCard> _visible = new();

    /// <summary>Raised when the user clicks the star on a card.</summary>
    public event EventHandler<GameCard>? FavoriteToggleRequested;

    /// <summary>Raised when the user double-clicks a card and wants its details.</summary>
    public event EventHandler<GameCard>? GameEditRequested;

    /// <summary>Raised when the user asks to re-check that every game file still exists.</summary>
    public event EventHandler? CheckFilesRequested;

    /// <summary>Raised when the user opens the storage locations screen.</summary>
    public event EventHandler? StorageRequested;

    private void OnStorageClicked(object sender, RoutedEventArgs e) => StorageRequested?.Invoke(this, EventArgs.Empty);

    /// <summary>Shows the outcome of the last file check next to the button.</summary>
    public void SetCheckStatus(string text) => CheckStatusText.Text = text;

    public void SetCheckBusy(bool busy) => CheckFilesButton.IsEnabled = !busy;

    private void OnCheckFilesClicked(object sender, RoutedEventArgs e) => CheckFilesRequested?.Invoke(this, EventArgs.Empty);

    public GameLibraryView()
    {
        InitializeComponent();
        GamesListBox.ItemsSource = _visible;
        SearchBox.TextChanged += (_, _) => ApplyFilter();
        ConsoleFilterBox.SelectionChanged += (_, _) => ApplyFilter();
        SortBox.SelectionChanged += (_, _) => ApplyFilter();
        GamesListBox.MouseDoubleClick += (_, _) =>
        {
            if (GamesListBox.SelectedItem is GameCard card)
            {
                GameEditRequested?.Invoke(this, card);
            }
        };
    }

    /// <summary>Fills the grid from the library. Real rows only; no placeholder data.</summary>
    public void Load(
        IEnumerable<GameCard> games,
        IEnumerable<string> consoles,
        string title,
        string emptyText,
        IReadOnlyList<string>? sortOptions = null,
        string? checkFilesLabel = null,
        string? searchPlaceholder = null,
        string? favoritesLabel = null,
        string? storageLabel = null)
    {
        _all.Clear();
        foreach (var game in games)
        {
            _all.Add(game);
        }

        LibraryTitleText.Text = title;
        CheckFilesButton.Content = checkFilesLabel ?? "Check files";
        StorageButton.Content = storageLabel ?? "Storage locations";
        FavoritesFilterButton.ToolTip = favoritesLabel ?? "Favorites";
        FavoritesFilterButton.Visibility = Visibility.Visible;
        SearchWatermark.Text = searchPlaceholder ?? string.Empty;
        EmptyStateText.Text = emptyText;

        ConsoleFilterBox.Items.Clear();
        ConsoleFilterBox.Items.Add(string.Empty);
        foreach (var console in consoles)
        {
            ConsoleFilterBox.Items.Add(console);
        }

        ConsoleFilterBox.SelectedIndex = 0;

        SortBox.Items.Clear();
        foreach (var option in sortOptions ?? new[] { "A-Z", "Z-A", "Console" })
        {
            SortBox.Items.Add(option);
        }

        SortBox.SelectedIndex = 0;
        ApplyFilter();
    }

    private void OnFavoriteClicked(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: GameCard card })
        {
            FavoriteToggleRequested?.Invoke(this, card);
        }
    }

    private bool _favoritesOnly;

    private void OnFavoritesOnlyClicked(object sender, RoutedEventArgs e)
    {
        _favoritesOnly = !_favoritesOnly;
        FavoritesFilterStar.Fill = _favoritesOnly
            ? (System.Windows.Media.Brush)FindResource("AccentBrush")
            : System.Windows.Media.Brushes.Transparent;
        FavoritesFilterStar.Stroke = _favoritesOnly
            ? (System.Windows.Media.Brush)FindResource("AccentBrush")
            : (System.Windows.Media.Brush)FindResource("TextSecondaryBrush");
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var console = ConsoleFilterBox.SelectedItem as string;

        var favoritesOnly = _favoritesOnly;

        var filtered = _all.Where(game =>
            (query.Length == 0 || game.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            && (string.IsNullOrEmpty(console) || string.Equals(game.ConsoleName, console, StringComparison.CurrentCulture))
            && (!favoritesOnly || game.IsFavorite));

        filtered = SortBox.SelectedIndex switch
        {
            1 => filtered.OrderByDescending(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
            2 => filtered.OrderBy(g => g.ConsoleName, StringComparer.CurrentCulture)
                .ThenBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
            _ => filtered.OrderBy(g => g.Title, StringComparer.CurrentCultureIgnoreCase),
        };

        _visible.Clear();
        foreach (var game in filtered)
        {
            _visible.Add(game);
        }

        EmptyStatePanel.Visibility = _visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>One row in the library grid.</summary>
public sealed record GameCard(
    Guid Id,
    string Title,
    string ConsoleName,
    string MissingLabel = "",
    string FilePath = "",
    string? CoverPath = null,
    bool IsFavorite = false)
{
    public string FavoriteMark => IsFavorite ? "\u2605" : "\u2606";

    public string FavoriteHint => IsFavorite ? "إزالة من المفضلة" : "إضافة للمفضلة";
}
