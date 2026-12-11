using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Application.Diagnostics;

namespace ZamanGames.App.Views;

/// <summary>One diagnostic line: the localized label and its severity.</summary>
public sealed class DiagnosticRow
{
    public DiagnosticRow(string label, string severityText, Brush severityBrush)
    {
        Label = label;
        SeverityText = severityText;
        SeverityBrush = severityBrush;
    }

    public string Label { get; }

    public string SeverityText { get; }

    public Brush SeverityBrush { get; }
}

/// <summary>
/// Control center: the checks that answer "can this install work?" and the honest state of the
/// product today. Nothing here is a promise about emulation, only about this installation.
/// </summary>
public partial class DiagnosticsView : UserControl
{
    private readonly ObservableCollection<DiagnosticRow> _rows = new();

    public event EventHandler? RerunRequested;

    public DiagnosticsView()
    {
        InitializeComponent();
        ChecksItems.ItemsSource = _rows;
    }

    public void Load(
        IReadOnlyList<DiagnosticCheck> checks,
        string title,
        string rerunLabel,
        string hint,
        Func<DiagnosticCheck, string> label,
        Func<CheckSeverity, string> severityText,
        Func<CheckSeverity, Brush> severityBrush,
        string summary)
    {
        TitleText.Text = title;
        RerunButton.Content = rerunLabel;
        HintText.Text = hint;
        SummaryText.Text = summary;

        _rows.Clear();
        foreach (var check in checks)
        {
            _rows.Add(new DiagnosticRow(label(check), severityText(check.Severity), severityBrush(check.Severity)));
        }
    }

    /// <summary>
    /// Draws a synthetic frame through the same conversion a real core's frame takes. This is a
    /// display self-check, not a game: it proves the path from core bytes to pixels works.
    /// </summary>
    public void ShowTestPattern(ZamanGames.Application.Emulation.LibretroFrame frame, string label)
    {
        PatternSurface.Render(frame);
        PatternLabel.Text = label;
    }

    /// <summary>
    /// Labels the input box. The box is a live test: the window feeds every key press into the same
    /// mapping a game would use, so what appears here is the pad a core would read, not a mock.
    /// </summary>
    public void SetInputLabels(string title, string hint, string nonePressed)
    {
        InputTitle.Text = title;
        InputHint.Text = hint;
        InputValue.Text = nonePressed;
    }

    /// <summary>Shows the buttons currently held, or the "nothing pressed" text.</summary>
    public void ShowPressedButtons(string? pressed, string nonePressed) =>
        InputValue.Text = string.IsNullOrEmpty(pressed) ? nonePressed : pressed;

    private void OnRerunClicked(object sender, RoutedEventArgs e) => RerunRequested?.Invoke(this, EventArgs.Empty);
}
