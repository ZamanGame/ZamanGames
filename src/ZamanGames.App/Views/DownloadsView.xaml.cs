using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Application.Downloads;
using ZamanGames.Localization;

namespace ZamanGames.App.Views;

/// <summary>
/// Downloads and components: every download the program has been asked for, what it is doing right
/// now, and a way to stop it. Nothing here is simulated - the rows come from the queue that is
/// actually moving bytes.
/// </summary>
public partial class DownloadsView : UserControl
{
    private DownloadQueue? _queue;
    private Localizer? _localizer;

    public DownloadsView()
    {
        InitializeComponent();
        Unloaded += (_, _) => Detach();
    }

    public void Load(DownloadQueue queue, Localizer localizer, Func<string, string>? digits = null)
    {
        Detach();
        _queue = queue;
        _localizer = localizer;
        _localizer = localizer;
        TitleText.Text = localizer["nav.downloads"];
        _digits = digits;
        queue.Changed += Rebuild;
        Rebuild();
    }

    private Func<string, string>? _digits;

    private void Detach()
    {
        if (_queue is not null)
        {
            _queue.Changed -= Rebuild;
            _queue = null;
        }
    }

    private void Rebuild()
    {
        if (_queue is null || _localizer is null)
        {
            return;
        }

        var items = _queue.Items;
        SummaryText.Text = string.Format(
            CultureInfo.CurrentCulture,
            _localizer["downloads.summary"],
            _localizer.Count("checks", items.Count));

        RowsPanel.Children.Clear();
        if (items.Count == 0)
        {
            RowsPanel.Children.Add(new TextBlock
            {
                Text = _localizer["downloads.empty"],
                FontSize = 13,
                TextWrapping = TextWrapping.Wrap,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
            });
            return;
        }

        foreach (var item in items)
        {
            RowsPanel.Children.Add(Row(item));
        }
    }

    private Border Row(DownloadItem item)
    {
        var localizer = _localizer!;
        var card = new Border
        {
            Background = (Brush)FindResource("SurfaceBrush"),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(18, 12, 18, 12),
            Margin = new Thickness(0, 0, 0, 10),
        };

        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = item.FileName,
            FontSize = 15,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
        });

        var state = item.State switch
        {
            DownloadState.Queued => localizer["downloads.queued"],
            DownloadState.Running => localizer["downloads.running"],
            DownloadState.Done => localizer["downloads.done"],
            DownloadState.Cancelled => localizer["downloads.cancelled"],
            _ => localizer["downloads.failed"],
        };

        var detail = item.State == DownloadState.Failed && !string.IsNullOrWhiteSpace(item.Error)
            ? state + " — " + item.Error
            : state;

        text.Children.Add(new TextBlock
        {
            Text = detail,
            FontSize = 12,
            Margin = new Thickness(0, 4, 0, 0),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
        });

        if (item.State is DownloadState.Running or DownloadState.Queued)
        {
            text.Children.Add(new ProgressBar
            {
                Height = 4,
                Margin = new Thickness(0, 8, 0, 0),
                Minimum = 0,
                Maximum = 1,
                Value = item.Progress ?? 0,
                IsIndeterminate = item.Progress is null,
                BorderThickness = new Thickness(0),
                Background = (Brush)FindResource("NavBackgroundBrush"),
                Foreground = (Brush)FindResource("AccentBrush"),
            });
        }

        Grid.SetColumn(text, 0);
        grid.Children.Add(text);

        if (item.State is DownloadState.Running or DownloadState.Queued)
        {
            var cancel = new Button
            {
                Content = localizer["downloads.cancel"],
                Width = 90,
                Height = 30,
                Margin = new Thickness(12, 0, 0, 0),
                BorderThickness = new Thickness(0),
                VerticalAlignment = VerticalAlignment.Center,
                Background = (Brush)FindResource("SurfaceBrush"),
                Foreground = (Brush)FindResource("TextPrimaryBrush"),
            };
            cancel.Click += (_, _) => _queue?.Cancel(item.Id);
            Grid.SetColumn(cancel, 1);
            grid.Children.Add(cancel);
        }

        card.Child = grid;
        return card;
    }
}
