using System.Globalization;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Localization;

namespace ZamanGames.App.Views;

/// <summary>
/// About: what this build is, what it runs on, and where the licences are. Every line is read from
/// the running program or from a file it ships with, so nothing here can drift from the build.
/// </summary>
public partial class AboutView : UserControl
{
    public AboutView()
    {
        InitializeComponent();
    }

    public void Load(Localizer localizer, string dataRoot, Func<string, string>? digits = null)
    {
        string Format(string format, params object[] args)
        {
            var text = string.Format(CultureInfo.CurrentCulture, format, args);
            return digits is null ? text : digits(text);
        }

        TitleText.Text = localizer["nav.about"];
        SummaryText.Text = localizer["about.summary"];
        CreditsTitle.Text = localizer["about.credits"];

        var assembly = Assembly.GetEntryAssembly() ?? typeof(AboutView).Assembly;
        // The informational version carries the whole commit hash; a person needs the number and a
        // short hash, not eighty characters.
        var full = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                   ?? assembly.GetName().Version?.ToString()
                   ?? "unknown";
        var plus = full.IndexOf('+', StringComparison.Ordinal);
        var version = plus > 0 && full.Length > plus + 8
            ? full[..plus] + "+" + full[(plus + 1)..(plus + 8)]
            : full;
        var runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription;

        FactsPanel.Children.Add(Fact(localizer["about.version"], version));
        FactsPanel.Children.Add(Fact(localizer["about.runtime"], runtime));
        FactsPanel.Children.Add(Fact(localizer["about.data"], dataRoot));
        FactsPanel.Children.Add(Fact(localizer["about.license"], localizer["about.licenseValue"]));
        // What used to sit on the home screen as a diagnostics card lives here, where it is wanted.
        FactsPanel.Children.Add(Fact(localizer["system.coreApi"], "v" + ZamanGames.Core.Contracts.CoreContract.Version));
        FactsPanel.Children.Add(Fact(localizer["footer.log"], System.IO.Path.Combine(dataRoot, "logs")));

        CreditsText.Text = Format(
            localizer["about.creditsText"],
            "libretro", "OpenBIOS", "Mesa", "SauceControl/ps1-bare-metal");
    }

    private TextBlock Fact(string label, string value)
    {
        var text = new TextBlock
        {
            FontSize = 13,
            Margin = new Thickness(0, 0, 0, 8),
            TextWrapping = TextWrapping.Wrap,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            Text = label + ": " + value,
        };

        return text;
    }
}
