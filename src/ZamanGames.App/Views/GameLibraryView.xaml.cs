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
    /// <summary>
    /// The visible grid is a whole number of card rows tall. A grid whose viewport is not a multiple
    /// of the row height always leaves one row sliced at the bottom edge, which reads as a drawing
    /// fault rather than as "there is more below".
    /// </summary>
    private void OnGamesListSizeChanged(object sender, SizeChangedEventArgs e)
    {
        // The list used to snap its own height to a whole number of rows, so a window tall enough
        // for one and a half rows showed one row and left the rest empty: nine games in a library
        // looked like three, with a scrollbar nobody expects. It now fills the space it is given and
        // scrolls, which is what a grid of cards should do.
        GamesListBox.ClearValue(HeightProperty);
        GamesListBox.VerticalAlignment = VerticalAlignment.Stretch;
    }

    /// <summary>The grid's own numbers, so the layout can be checked without looking at a picture.</summary>
    public string DescribeGridLayout()
    {
        const double RowHeight = 292 + 16;
        var viewport = Math.Round(GamesListBox.ActualHeight, 1);
        var cards = GamesListBox.Items.Count;
        var whole = (int)Math.Floor(viewport / RowHeight);
        var remainder = Math.Round(viewport - (whole * RowHeight), 1);
        return $"library grid: cards={cards} rowHeight={RowHeight} viewport={viewport} " +
               $"wholeRows={whole} remainder={remainder} clipped={remainder > 0.5}";
    }

    public void Load(
        IEnumerable<GameCard> games,
        IEnumerable<string> consoles,
        string title,
        string emptyText,
        IReadOnlyList<string>? sortOptions = null,
        string? checkFilesLabel = null,
        string? searchPlaceholder = null,
        string? favoritesLabel = null,
        string? storageLabel = null,
        string? allConsolesLabel = null)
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

        // The first entry says what the filter is, instead of being an empty box with only a chevron.
        ConsoleFilterBox.Items.Clear();
        ConsoleFilterBox.Items.Add(allConsolesLabel ?? "All consoles");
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
        var console = ConsoleFilterBox.SelectedIndex <= 0 ? null : ConsoleFilterBox.SelectedItem as string;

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

    /// <summary>The letter a card shows when the game has no cover of its own.</summary>
    public string Initial =>
        string.IsNullOrWhiteSpace(Title) ? "?" : Title.Trim().Substring(0, 1).ToUpperInvariant();

    /// <summary>
    /// A cover colour for a game without artwork, chosen by its console so every game on the same
    /// console looks like it belongs together. A grey rectangle with a name in it reads as a lost
    /// picture; a coloured block with a letter reads as a cover that was designed.
    /// </summary>
    public string CoverBackground
    {
        get
        {
            string[] palette = { "#1F6FEB", "#7A3FBF", "#C1462E", "#2E8B57", "#B8860B", "#3D5A80" };
            var hash = 0;
            foreach (var c in ConsoleName ?? string.Empty)
            {
                hash = (hash * 31 + c) & 0x7FFFFFFF;
            }

            return palette[hash % palette.Length];
        }
    }

    public string FavoriteHint => IsFavorite ? "إزالة من المفضلة" : "إضافة للمفضلة";
}
