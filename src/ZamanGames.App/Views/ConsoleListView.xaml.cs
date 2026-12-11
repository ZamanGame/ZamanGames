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

    public void Load(
        IReadOnlyList<ConsoleRow> consoles,
        int withGames,
        string title,
        string summaryFormat,
        string gamesFormat,
        Func<ZamanGames.Domain.Enums.SupportStatus, string> statusText,
        Func<ZamanGames.Domain.Enums.SupportStatus, Brush> statusBrush)
    {
        TitleText.Text = title;
        SummaryText.Text = string.Format(CultureInfo.CurrentCulture, summaryFormat, consoles.Count, withGames);

        _rows.Clear();
        foreach (var console in consoles)
        {
            _rows.Add(new ConsoleListRow(
                console.Name,
                console.Manufacturer,
                string.Format(CultureInfo.CurrentCulture, gamesFormat, console.GameCount),
                statusText(console.Status),
                statusBrush(console.Status)));
        }
    }
}
