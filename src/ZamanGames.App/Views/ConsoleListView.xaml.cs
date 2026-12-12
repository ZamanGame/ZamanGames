using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Application.Library;

namespace ZamanGames.App.Views;

/// <summary>One system on the console screen: name, maker, how many games it holds and its honest status.</summary>
public sealed class ConsoleListRow
{
    public ConsoleListRow(string name, string manufacturer, string gamesText, string statusText, Brush statusBrush)
    {
        Name = name;
        Manufacturer = manufacturer;
        GamesText = gamesText;
        StatusText = statusText;
        StatusBrush = statusBrush;
    }

    public string Name { get; }

    public string Manufacturer { get; }

    public string GamesText { get; }

    public string StatusText { get; }

    public Brush StatusBrush { get; }
}

/// <summary>
/// Console screen: every system the product knows, in the owner's order, with how many games of
/// the library belong to it and what the app can actually do with it today.
/// </summary>
public partial class ConsoleListView : UserControl
{
    private readonly ObservableCollection<ConsoleListRow> _rows = new();

    public ConsoleListView()
    {
        InitializeComponent();
        ConsolesItems.ItemsSource = _rows;
    }

    /// <summary>
    /// The visible list is a whole number of rows tall. A scroll area whose height is not a multiple
    /// of its row height always shows one row cut in half at the bottom, which reads as a rendering
    /// fault; snapping the height removes it.
    /// </summary>
    private void OnRowsScrollSizeChanged(object sender, System.Windows.SizeChangedEventArgs e)
    {
        const double RowHeight = 40;
        if (e.NewSize.Height <= 0)
        {
            return;
        }

        var whole = Math.Floor(e.NewSize.Height / RowHeight) * RowHeight;
        if (whole > 0 && Math.Abs(RowsScroll.Height - whole) > 0.5)
        {
            RowsScroll.Height = whole;
        }
    }

    public void Load(
        IReadOnlyList<ConsoleRow> consoles,
        int withGames,
        string title,
        string summaryFormat,
        Func<int, string> gameCountText,
        Func<ZamanGames.Domain.Enums.SupportStatus, string> statusText,
        Func<ZamanGames.Domain.Enums.SupportStatus, Brush> statusBrush,
        Func<string, string>? digits = null)
    {
        // The screen formats first and the caller's digit rule runs after, so an Arabic screen shows
        // Arabic-Indic digits in every number it prints.
        string Format(string format, params object[] args)
        {
            var text = string.Format(CultureInfo.CurrentCulture, format, args);
            return digits is null ? text : digits(text);
        }

        TitleText.Text = title;
        SummaryText.Text = Format(summaryFormat, consoles.Count, withGames);

        _rows.Clear();
        foreach (var console in consoles)
        {
            _rows.Add(new ConsoleListRow(
                console.Name,
                console.Manufacturer,
                gameCountText(console.GameCount),
                statusText(console.Status),
                statusBrush(console.Status)));
        }
    }
}
