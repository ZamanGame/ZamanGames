using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Application.Storage;

namespace ZamanGames.App.Views;

/// <summary>One row in the storage list: the path, whether it is the primary root, and if it is reachable.</summary>
public sealed class StorageRootRow
{
    public StorageRootRow(Guid id, string path, string kindText, string stateText, string primaryMark, bool isPrimary, bool isAvailable, Brush stateBrush, string gamesText)
    {
        Id = id;
        Path = path;
        KindText = kindText;
        StateText = stateText;
        PrimaryMark = primaryMark;
        IsPrimary = isPrimary;
        IsAvailable = isAvailable;
        StateBrush = stateBrush;
        GamesText = gamesText;
    }

    /// <summary>How many library games live under this root.</summary>
    public string GamesText { get; }

    /// <summary>Kind and game count on one line; a single bound string avoids Run.Text's TwoWay default.</summary>
    public string Summary => $"{KindText} · {GamesText}";

    public Guid Id { get; }

    public string Path { get; }

    public string KindText { get; }

    public string StateText { get; }

    /// <summary>Empty for a non-primary root, a word for the primary one (glyph stars render as boxes under Wine).</summary>
    public string PrimaryMark { get; }

    public bool IsPrimary { get; }

    public bool IsAvailable { get; }

    public Brush StateBrush { get; }
}

/// <summary>
/// Storage locations screen: every root the library lives on, whether it is reachable right now,
/// and one scan that covers all of them. A root on an unplugged drive is shown as unavailable and
/// kept, never silently dropped.
/// </summary>
public partial class StorageLocationsView : UserControl
{
    private readonly ObservableCollection<StorageRootRow> _rows = new();

    public event EventHandler? AddFolderRequested;

    public event EventHandler<Guid>? RemoveRequested;

    public event EventHandler<Guid>? SetPrimaryRequested;

    public event EventHandler? ScanAllRequested;

    public event EventHandler? CancelScanRequested;

    public StorageLocationsView()
    {
        InitializeComponent();
        RootsListBox.ItemsSource = _rows;
    }

    public Guid? SelectedId => (RootsListBox.SelectedItem as StorageRootRow)?.Id;

    public void Load(
        IReadOnlyList<StorageRootInfo> roots,
        string addFolder,
        string remove,
        string setPrimary,
        string scanAll,
        string cancel,
        string primaryMark,
        string kindText,
        string availableText,
        string unavailableText,
        string emptyText,
        Brush availableBrush,
        Brush unavailableBrush,
        string footer,
        string title,
        string gamesFormat)
    {
        TitleText.Text = title;
        AddFolderButton.Content = addFolder;
        RemoveButton.Content = remove;
        SetPrimaryButton.Content = setPrimary;
        ScanAllButton.Content = scanAll;
        CancelScanButton.Content = cancel;
        FooterText.Text = footer;

        _rows.Clear();
        foreach (var root in roots)
        {
            _rows.Add(new StorageRootRow(
                root.Id,
                root.Path,
                kindText,
                root.IsAvailable ? availableText : unavailableText,
                root.IsPrimary ? primaryMark : string.Empty,
                root.IsPrimary,
                root.IsAvailable,
                root.IsAvailable ? availableBrush : unavailableBrush,
                string.Format(System.Globalization.CultureInfo.CurrentCulture, gamesFormat, root.GameCount)));
        }

        EmptyText.Text = emptyText;
        EmptyText.Visibility = roots.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    public void SetStatus(string text) => StatusText.Text = text;

    public void SetBusy(bool busy)
    {
        AddFolderButton.IsEnabled = !busy;
        RemoveButton.IsEnabled = !busy;
        SetPrimaryButton.IsEnabled = !busy;
        ScanAllButton.IsEnabled = !busy;
        CancelScanButton.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
        ScanProgressBar.Visibility = busy ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnAddFolderClicked(object sender, RoutedEventArgs e) => AddFolderRequested?.Invoke(this, EventArgs.Empty);

    private void OnRemoveClicked(object sender, RoutedEventArgs e)
    {
        if (SelectedId is Guid id)
        {
            RemoveRequested?.Invoke(this, id);
        }
        else
        {
            SetStatus(StatusText.Text);
        }
    }

    private void OnSetPrimaryClicked(object sender, RoutedEventArgs e)
    {
        if (SelectedId is Guid id)
        {
            SetPrimaryRequested?.Invoke(this, id);
        }
    }

    private void OnScanAllClicked(object sender, RoutedEventArgs e) => ScanAllRequested?.Invoke(this, EventArgs.Empty);

    private void OnCancelScanClicked(object sender, RoutedEventArgs e) => CancelScanRequested?.Invoke(this, EventArgs.Empty);
}
