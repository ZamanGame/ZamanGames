using System.Windows.Controls;
using ZamanGames.Application.Library;

namespace ZamanGames.App.Views;

/// <summary>
/// A browsing section built from real library rows: the arcade list and the era timeline. It shows
/// the count it is built from and, when there is nothing, says so instead of an empty card.
/// </summary>
public partial class SectionView : UserControl
{
    public SectionView() => InitializeComponent();

    /// <summary>One row as the list binds it.</summary>
    public sealed record SectionRowView(string Title, string Subtitle, string Detail);

    /// <summary>
    /// Loads a section. Every word on this screen comes from the caller's language: the summary, the
    /// per-row game count and the empty state, so an Arabic screen never shows an English sentence.
    /// </summary>
    public void Load(SectionContent content, string summary, int gameCount, ZamanGames.Localization.Localizer localizer, string emptyText)
    {
        SummaryText.Text = summary;
        RowsList.ItemsSource = content.Rows
            .Select(row => new SectionRowView(row.Title, localizer.Count("games", row.GameCount), row.Detail))
            .ToList();

        var empty = content.IsEmpty;
        EmptyText.Text = emptyText;
        EmptyText.Visibility = empty ? System.Windows.Visibility.Visible : System.Windows.Visibility.Collapsed;
        RowsList.Visibility = empty ? System.Windows.Visibility.Collapsed : System.Windows.Visibility.Visible;
    }
}
