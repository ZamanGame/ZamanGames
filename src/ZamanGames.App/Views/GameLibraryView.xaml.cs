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

    public GameLibraryView()
    {
        InitializeComponent();
        GamesListBox.ItemsSource = _visible;
        SearchBox.TextChanged += (_, _) => ApplyFilter();
        ConsoleFilterBox.SelectionChanged += (_, _) => ApplyFilter();
    }

    /// <summary>Fills the grid from the library. Real rows only; no placeholder data.</summary>
    public void Load(IEnumerable<GameCard> games, IEnumerable<string> consoles, string title, string emptyText)
    {
        _all.Clear();
        foreach (var game in games)
        {
            _all.Add(game);
        }

        LibraryTitleText.Text = title;
        EmptyStateText.Text = emptyText;

        ConsoleFilterBox.Items.Clear();
        ConsoleFilterBox.Items.Add(string.Empty);
        foreach (var console in consoles)
        {
            ConsoleFilterBox.Items.Add(console);
        }

        ConsoleFilterBox.SelectedIndex = 0;
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var console = ConsoleFilterBox.SelectedItem as string;

        var filtered = _all.Where(game =>
            (query.Length == 0 || game.Title.Contains(query, StringComparison.CurrentCultureIgnoreCase))
            && (string.IsNullOrEmpty(console) || string.Equals(game.ConsoleName, console, StringComparison.CurrentCulture)));

        _visible.Clear();
        foreach (var game in filtered)
        {
            _visible.Add(game);
        }

        EmptyStatePanel.Visibility = _visible.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}

/// <summary>One row in the library grid.</summary>
public sealed record GameCard(string Title, string ConsoleName);
