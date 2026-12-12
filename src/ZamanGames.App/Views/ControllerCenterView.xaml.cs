using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ZamanGames.Application.Controllers;
using ZamanGames.Localization;

namespace ZamanGames.App.Views;

/// <summary>
/// Controller centre: the pads the app has seen, the mappings that exist and the dead zone each one
/// uses, plus the standard pad layout with the ids a core expects. A dead zone changed here is stored
/// against the mapping it belongs to, so the number on screen is the number the launch path reads.
/// </summary>
public partial class ControllerCenterView : UserControl
{
    public ControllerCenterView()
    {
        InitializeComponent();
    }

    /// <summary>Raised when a dead zone is dragged to a new value; the window saves it.</summary>
    public event EventHandler<(int ProfileId, double DeadZone)>? DeadZoneChanged;

    /// <summary>Raised when the user asks for the standard pad layout to be written.</summary>
    public event EventHandler? DefaultMapRequested;

    /// <summary>Raised when the user asks the program to report what it can see of the pad.</summary>
    public event EventHandler? SelfCheckRequested;

    /// <summary>Raised with the action the user wants to bind to the next button they press.</summary>
    public event EventHandler<string>? BindRequested;

    private int _deviceCount;
    private int _mapCount;
    private int _buttonCount;

    /// <summary>What the screen is showing, in numbers a CI job can check without the picture.</summary>
    public string DescribeState() =>
        $"devices={_deviceCount} maps={_mapCount} buttons={_buttonCount}{DescribeSlider()}";

    /// <summary>
    /// The slider's geometry, measured from the laid-out controls: where the thumb sits along the
    /// track and how much of the track is filled. A slider whose fill starts at the wrong end looks
    /// plausible in a picture, so the numbers are reported instead of being judged by eye.
    /// </summary>
    private string DescribeSlider()
    {
        var slider = FindChild<Slider>(this);
        if (slider is null)
        {
            return " slider=none";
        }

        var track = FindChild<System.Windows.Controls.Primitives.Track>(slider);
        var thumb = track?.Thumb;
        if (track is null || thumb is null || track.ActualWidth <= 0)
        {
            return " slider=unmeasured";
        }

        var thumbLeft = thumb.TranslatePoint(new Point(0, 0), track).X;
        var thumbCentre = thumbLeft + (thumb.ActualWidth / 2);
        var fraction = (slider.Value - slider.Minimum) / (slider.Maximum - slider.Minimum);

        // The filled part must run from the right-hand end of the track to the thumb, because that end
        // is the minimum in a right-to-left layout.
        var filledFromRight = Math.Abs((track.ActualWidth - thumbCentre) - (fraction * track.ActualWidth)) < 3;
        return string.Format(
            System.Globalization.CultureInfo.InvariantCulture,
            " slider=value{0:0.00}/fraction{1:0.00}/track{2:0}/thumbX{3:0}/fillsFromMin{4}",
            slider.Value,
            fraction,
            track.ActualWidth,
            thumbLeft,
            filledFromRight);
    }

    private static T? FindChild<T>(System.Windows.DependencyObject root) where T : System.Windows.DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
            {
                return match;
            }

            var nested = FindChild<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }

    public void Load(
        Localizer localizer,
        IReadOnlyList<ControllerDeviceRow> devices,
        IReadOnlyList<ControllerMapRow> maps,
        string? status)
    {
        var far = localizer.RightToLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
        var farText = localizer.RightToLeft ? TextAlignment.Left : TextAlignment.Right;

        _deviceCount = devices.Count;
        _mapCount = maps.Count;
        _buttonCount = ControllerCenterService.StandardButtons.Count;

        TitleText.Text = localizer["nav.controllerCenter"];
        SummaryText.Text = string.IsNullOrWhiteSpace(status) ? localizer["controller.summary"] : status!;

        DevicesLabel.Text = localizer["controller.devices"];
        DevicePanel.Children.Clear();
        if (devices.Count == 0)
        {
            DevicesEmptyText.Text = localizer["controller.noDevices"];
            DevicesEmptyText.Visibility = Visibility.Visible;
        }
        else
        {
            foreach (var device in devices)
            {
                DevicePanel.Children.Add(Line(
                    $"{device.Name} — {device.Api} — {(device.IsConnected ? localizer["controller.connected"] : localizer["controller.lastSeen"])}",
                    localizer["controller.lastSeenAt"] + " " + device.LastSeenAt.LocalDateTime.ToString("yyyy-MM-dd HH:mm"),
                    far,
                    farText));
            }
        }

        MapsLabel.Text = localizer["controller.maps"];
        MapPanel.Children.Clear();
        if (maps.Count == 0)
        {
            MapsEmptyText.Text = localizer["controller.noMaps"];
            MapsEmptyText.Visibility = Visibility.Visible;
            CreateDefaultButton.Content = new TextBlock { Text = localizer["controller.createDefault"], TextAlignment = TextAlignment.Center };
            CreateDefaultButton.Visibility = Visibility.Visible;
            CreateDefaultButton.Click += (_, _) => DefaultMapRequested?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            foreach (var map in maps)
            {
                MapPanel.Children.Add(MapRow(localizer, map, far, farText));
            }
        }

        SelfCheckButton.Content = new TextBlock
        {
            Text = localizer["controller.selfCheck"],
            TextAlignment = TextAlignment.Center,
        };
        SelfCheckButton.Click += (_, _) => SelfCheckRequested?.Invoke(this, EventArgs.Empty);

        ButtonsLabel.Text = localizer["controller.buttons"];
        ButtonsHintText.Text = localizer["controller.buttonsHint"];
        // Each cell is a button: pressing it starts a capture for that action, so a binding is made by
        // pressing the pad rather than by typing a number.
        ButtonPanel.Children.Clear();
        foreach (var (name, id) in ControllerCenterService.StandardButtons)
        {
            var cell = new Button
            {
                Content = new TextBlock
                {
                    Text = $"{name} = {localizer.Number(id)}",
                    FontSize = 12,
                    FlowDirection = FlowDirection.LeftToRight,
                },
                Margin = new Thickness(0, 0, 4, 4),
                Padding = new Thickness(6, 4, 6, 4),
                HorizontalContentAlignment = HorizontalAlignment.Center,
                ToolTip = localizer["controller.bindHint"],
            };

            var action = name;
            cell.Click += (_, _) => BindRequested?.Invoke(this, action);
            ButtonPanel.Children.Add(cell);
        }
    }

    private UIElement MapRow(Localizer localizer, ControllerMapRow map, HorizontalAlignment far, TextAlignment farText)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 14) };

        var scope = map.Scope switch
        {
            ZamanGames.Domain.Enums.ControllerProfileScope.Global => localizer["controller.scopeGlobal"],
            ZamanGames.Domain.Enums.ControllerProfileScope.Console => map.ConsoleName ?? localizer["controller.scopeConsole"],
            _ => map.GameName ?? localizer["controller.scopeGame"],
        };

        var heading = new TextBlock
        {
            Text = $"{map.Name} — {scope} — " +
                   localizer.Count(map.ButtonCount, "زرار واحد", "زرارين", "أزرار", "زرارًا"),
            FontSize = 13,
            HorizontalAlignment = far,
            TextAlignment = farText,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
        };
        panel.Children.Add(heading);

        var sliderRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = far };
        var slider = new Slider
        {
            Name = "DeadZoneSlider",
            Minimum = 0.05,
            Maximum = 0.40,
            Value = map.DeadZone,
            MinWidth = 240,
            MaxWidth = 420,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            TickFrequency = 0.05,
            IsSnapToTickEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
            // Laid out left to right and reversed, so the minimum sits at the right-hand end and the
            // filled part grows from there to the thumb - the direction the value is read in.
            FlowDirection = FlowDirection.LeftToRight,
            IsDirectionReversed = true,
        };
        var value = new TextBlock
        {
            Text = localizer.Number(map.DeadZone, 2),
            FontSize = 12,
            Width = 52,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            FlowDirection = FlowDirection.LeftToRight,
            TextAlignment = TextAlignment.Center,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
        };

        var profileId = map.Id;
        slider.ValueChanged += (_, args) =>
        {
            value.Text = localizer.Number(args.NewValue, 2);
            DeadZoneChanged?.Invoke(this, (profileId, args.NewValue));
        };

        sliderRow.Children.Add(new TextBlock
        {
            Text = localizer["controller.deadZone"],
            FontSize = 12,
            Margin = new Thickness(0, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = (Brush)FindResource("TextSecondaryBrush"),
        });
        sliderRow.Children.Add(value);
        sliderRow.Children.Add(slider);
        panel.Children.Add(sliderRow);
        return panel;
    }

    /// <summary>Shows the one line the user can copy and send, exactly as the program reported it.</summary>
    public void ShowSelfCheck(string line)
    {
        SelfCheckText.Text = line;
        SelfCheckText.Visibility = Visibility.Visible;
    }

    private static UIElement Line(string title, string detail, HorizontalAlignment far, TextAlignment farText)
    {
        var panel = new StackPanel { Margin = new Thickness(0, 0, 0, 8), HorizontalAlignment = far };
        panel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13,
            HorizontalAlignment = far,
            TextAlignment = farText,
        });
        panel.Children.Add(new TextBlock
        {
            Text = detail,
            FontSize = 11,
            HorizontalAlignment = far,
            TextAlignment = farText,
            Opacity = 0.75,
        });
        return panel;
    }
}
