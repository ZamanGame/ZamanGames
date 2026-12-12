using System.Collections.ObjectModel;
using System.Globalization;
using System.Windows;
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
        if (e.NewSize.Height <= 0)
        {
            return;
        }

        var rowHeight = MeasureRowHeight();
        if (rowHeight <= 1)
        {
            return;
        }

        var whole = Math.Floor(e.NewSize.Height / rowHeight) * rowHeight;
        if (whole > 0 && (double.IsNaN(RowsScroll.Height) || Math.Abs(RowsScroll.Height - whole) > 0.5))
        {
            RowsScroll.Height = whole;
        }
    }

    /// <summary>
    /// The height one row really takes, measured from the row itself. A constant here is a trap: the
    /// template's 40 is the row's own height before its margins, so snapping to 40 while each row
    /// occupies 58 leaves the bottom row cut - which is exactly the fault this is meant to remove.
    /// </summary>
    private double MeasureRowHeight()
    {
        if (ConsolesItems.ItemContainerGenerator.ContainerFromIndex(0) is FrameworkElement container &&
            container.ActualHeight > 1)
        {
            return container.ActualHeight;
        }

        // Nothing realised yet: the template's row height plus its top and bottom margins.
        return 40 + 9 + 9;
    }

    /// <summary>
    /// The visible list's own numbers, for a check that does not depend on looking at a picture.
    /// </summary>
    public string DescribeListLayout()
    {
        var rowHeight = MeasureRowHeight();
        var viewport = Math.Round(RowsScroll.ActualHeight, 1);
        var rows = _rows.Count;
        var whole = rowHeight > 1 ? (int)Math.Floor(viewport / rowHeight) : 0;
        var remainder = Math.Round(viewport - (whole * rowHeight), 1);
        return $"console list: rows={rows} rowHeight={Math.Round(rowHeight, 1)} viewport={viewport} " +
               $"wholeRows={whole} remainder={remainder} clipped={rows > whole && remainder > 0.5}";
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
