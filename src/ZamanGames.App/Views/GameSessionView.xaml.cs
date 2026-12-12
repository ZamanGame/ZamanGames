using System.IO;
using System.Globalization;
using System.Windows.Controls;
using System.Windows.Threading;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;
using ZamanGames.Application.Saves;

namespace ZamanGames.App.Views;

/// <summary>
/// A running game: the core's frames on screen, the sound through the audio path, the keyboard on
/// the pad, and a panel that states the real numbers. Nothing here says a game runs unless a core
/// loaded it, and a stop leaves no thread, device or core behind.
/// </summary>
public partial class GameSessionView : UserControl, IDisposable
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(500) };

    private LibretroSession? _session;
    private LibretroRunner? _runner;
    private AudioOutput? _audio;
    private string? _coreName;
    private string _framesLabel = "Frames: {0}";
    private string _rateLabel = "Rate: {0} / {1} fps";
    private string _audioLabel = "Audio: {0} played, {1} dropped";
    private string _audioUnavailableLabel = "Audio: output not available ({0})";
    private string _audioNoDeviceLabel = "Sound: there is no audio device on this machine";
    private System.Windows.Media.Brush? _warningBrush;
    private string? _audioError;
    private SaveDataStore? _saves;
    private Guid _gameId;
    private string _stateSavedLabel = "State saved: {0}";
    private string _stateLoadedLabel = "State loaded";
    private string _stateNoneLabel = "No saved state yet";
    private string _stateFailedLabel = "The state was not saved: {0}";
    private string _slotLabel = "Slot {0}";
    private string _slotEmptyLabel = "empty";
    private string _slotInfoLabel = "{0} · {1} bytes";
    private string _stateDeletedLabel = "State deleted";
    private int _slot;

    /// <summary>How many state slots the screen offers.</summary>
    private const int SlotCount = 4;

    public GameSessionView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => Refresh();
    }

    /// <summary>Raised when the player stops the game, so the window can put the library back.</summary>
    public event EventHandler? Stopped;

    /// <summary>Whether a core is really running.</summary>
    public bool IsRunning => _runner is { IsRunning: true };

    /// <summary>
    /// Frames the core actually delivered before the session stopped. Kept after shutdown, because
    /// the proof that a console works is how many frames it produced, and that number has to
    /// survive the session that produced it.
    /// </summary>
    public int FramesDelivered { get; private set; }

    /// <summary>The rate the run reached, in frames per second, kept for the same reason.</summary>
    public double ActualFps { get; private set; }

    /// <summary>Sets the slot labels and fills the slot list.</summary>
    public void SetSlots(string slotLabel, string emptyLabel, string infoLabel, string deleteLabel, string deletedLabel)
    {
        _slotLabel = slotLabel;
        _slotEmptyLabel = emptyLabel;
        _slotInfoLabel = infoLabel;
        _stateDeletedLabel = deletedLabel;
        DeleteStateButton.Content = deleteLabel;

        SlotBox.Items.Clear();
        for (var slot = 0; slot < SlotCount; slot++)
        {
            SlotBox.Items.Add(string.Format(CultureInfo.CurrentCulture, _slotLabel, slot + 1));
        }

        SlotBox.SelectedIndex = 0;
        RefreshSlotLine();
    }

    /// <summary>
    /// Describes the selected slot: empty, or the date it was written and its size. A slot the user
    /// cannot see the state of is a slot they will overwrite by accident.
    /// </summary>
    private void RefreshSlotLine()
    {
        if (_saves is null || _gameId == Guid.Empty)
        {
            SlotText.Text = _slotEmptyLabel;
            return;
        }

        var info = _saves.DescribeState(_gameId, _slot);
        SlotText.Text = info is null
            ? _slotEmptyLabel
            : string.Format(
                CultureInfo.CurrentCulture,
                _slotInfoLabel,
                info.WrittenAt.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
                info.SizeBytes.ToString("N0", CultureInfo.CurrentCulture));
    }

    private void OnSlotChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
    {
        _slot = Math.Max(0, SlotBox.SelectedIndex);
        RefreshSlotLine();
    }

    private void OnDeleteStateClicked(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_saves is null || _gameId == Guid.Empty)
        {
            return;
        }

        _saves.DeleteState(_gameId, _slot);
        RefreshSlotLine();
        SaveText.Text = _stateDeletedLabel;
    }

    /// <summary>Names the controller mapping in force, so it is visible where it applies.</summary>
    public void SetControls(string label) => ControlsText.Text = label;

    /// <summary>Sets the labels this view shows; the window owns the language.</summary>
    public void SetLabels(
        string stop,
        string hint,
        string frames,
        string rate,
        string audio,
        string audioUnavailable,
        System.Windows.Media.Brush? warningBrush,
        string saveState = "Save state",
        string loadState = "Load state",
        string stateSaved = "State saved: {0}",
        string stateLoaded = "State loaded",
        string stateNone = "No saved state yet",
        string stateFailed = "The state was not saved: {0}",
        string audioNoDevice = "Sound: there is no audio device on this machine")
    {
        StopButton.Content = stop;
        HintText.Text = hint;
        _framesLabel = frames;
        _rateLabel = rate;
        _audioLabel = audio;
        _audioUnavailableLabel = audioUnavailable;
        _audioNoDeviceLabel = audioNoDevice;
        _warningBrush = warningBrush;
        SaveStateButton.Content = saveState;
        LoadStateButton.Content = loadState;
        _stateSavedLabel = stateSaved;
        _stateLoadedLabel = stateLoaded;
        _stateNoneLabel = stateNone;
        _stateFailedLabel = stateFailed;
    }

    /// <summary>
    /// Loads a game into a core and starts the loop. It returns the reason it could not, instead of
    /// showing a blank picture and leaving the user to guess.
    /// </summary>
    public string? Start(
        string corePath,
        string gamePath,
        IInputSource input,
        IAudioSinkFactory sinkFactory,
        Guid gameId = default,
        SaveDataStore? saves = null)
    {
        _gameId = gameId;
        _saves = saves;

        // The core is opened on the loop thread, not here. A hardware-rendered core gets a graphics
        // context from us, a context is current on one thread at a time, and on Windows the device
        // context belongs to the thread that took it - so the thread that drives the core has to be
        // the thread that opened it, or every frame it draws is read back from a context that is not
        // current, which is a screen of coloured noise.
        string? openError = null;
        using var ready = new ManualResetEventSlim(false);
        _session = null;
        _audio = null;

        _runner = new LibretroRunner(
            () =>
            {
                var session = _session;
                if (session is not null)
                {
                    session.Run(1);
                }
            },
            targetFps: 60,
            prepare: () =>
            {
                try
                {
                    var audio = new AudioOutput();
                    _audio = audio;
                    var session = LibretroSession.Open(corePath, AppPaths.SystemRoot, "ar", input, audio);

                    // Set before the core initialises: some options only take effect on init, and the
                    // product's own defaults are what make a core run without the user opening
                    // settings.
                    CoreOptionDefaults.Apply(session, CoreOptionDefaults.CoreIdFromPath(corePath));
                    var started = session.Start(gamePath);
                    if (!started.Loaded)
                    {
                        audio.Dispose();
                        _audio = null;
                        session.Dispose();
                        openError = started.Error ?? "the core refused the game";
                        return;
                    }

                    _session = session;
                    _coreName = Path.GetFileNameWithoutExtension(corePath);

                    // A battery save from an earlier session goes back into the core before the first
                    // frame, so the game continues instead of starting over.
                    if (_saves is not null && gameId != Guid.Empty)
                    {
                        var battery = _saves.LoadBattery(gameId);
                        if (battery is { Length: > 0 })
                        {
                            session.WriteSaveRam(battery);
                        }
                    }

                    var rate = (int)Math.Max(1, Math.Round(session.AvInfo.SampleRate));
                    if (!audio.Start(sinkFactory.Create(rate), rate))
                    {
                        // No device is not a failed launch: the game runs and the panel says there is
                        // no sound, in one labelled line, once.
                        _audioError = audio.Error ?? "-";
                    }

                    var fps = session.AvInfo.Fps > 1 ? session.AvInfo.Fps : 60;
                    if (_runner is { } runner)
                    {
                        runner.TargetFps = fps;
                    }
                }
                catch (Exception ex) when (ex is DllNotFoundException or MissingMethodException or BadImageFormatException or IOException)
                {
                    openError = $"{ex.GetType().Name}: {ex.Message}";
                }
                finally
                {
                    ready.Set();
                }
            });

        _runner.Start();

        // The core opens on the loop thread; the screen waits for the answer instead of showing a
        // blank picture and leaving the user to guess.
        if (!ready.Wait(TimeSpan.FromSeconds(30)))
        {
            Shutdown();
            return "the core did not start";
        }

        if (openError is not null)
        {
            Shutdown();
            return openError;
        }

        if (_session is null)
        {
            Shutdown();
            return "the core did not start";
        }

        _session.FrameReady += OnFrameReady;
        _timer.Start();
        Refresh();
        return null;
    }

    /// <summary>Stops everything this view started. Safe to call twice.</summary>
    public void Shutdown()
    {
        WriteBatterySave();
        FramesDelivered = _runner is null ? FramesDelivered : (int)_runner.Stats.Frames;
        ActualFps = _runner?.Stats.ActualFps ?? ActualFps;
        _timer.Stop();
        _session?.FrameReady -= OnFrameReady;
        _runner?.Stop();
        _runner?.Dispose();
        _runner = null;
        _audio?.Stop();
        _audio?.Dispose();
        _audio = null;
        _session?.Dispose();
        _session = null;
    }

    public void Dispose() => Shutdown();

    private void OnFrameReady(LibretroFrame frame)
    {
        // Frames arrive on the run loop's thread; the bitmap belongs to the UI thread.
        Dispatcher.BeginInvoke(
            DispatcherPriority.Render,
            new Action(() => Surface.Render(frame)));
    }

    private void Refresh()
    {
        var stats = _runner?.Stats ?? RunnerStats.Idle;
        FramesText.Text = string.Format(CultureInfo.CurrentCulture, _framesLabel, stats.Frames);
        RateText.Text = string.Format(
            CultureInfo.CurrentCulture,
            _rateLabel,
            stats.ActualFps.ToString("0.0", CultureInfo.CurrentCulture),
            (_runner?.TargetFps ?? 0).ToString("0.00", CultureInfo.CurrentCulture));

        var audio = _audio?.Stats;
        if (audio is { DeviceOpen: true })
        {
            AudioText.Text = string.Format(
                CultureInfo.CurrentCulture,
                _audioLabel,
                audio.FramesPlayed,
                audio.FramesDropped);
            AudioText.Foreground = (System.Windows.Media.Brush)FindResource("TextPrimaryBrush");
        }
        else if (_audioError is not null)
        {
            // One line, with its label, in the warning colour. Never a bare code and never twice.
            // A machine with no sound card says so in words instead of showing a driver code.
            AudioText.Text = ZamanGames.Application.Emulation.Audio.AudioFailureMessage.IsNoDevice(_audioError)
                ? _audioNoDeviceLabel
                : string.Format(
                    CultureInfo.CurrentCulture,
                    _audioUnavailableLabel,
                    ZamanGames.Localization.Bidi.Isolate(_audioError));
            AudioText.Foreground = _warningBrush ?? (System.Windows.Media.Brush)FindResource("DangerBrush");
        }

        StateText.Text = _coreName is null ? string.Empty : _coreName;
        ErrorText.Text = stats.Error ?? string.Empty;

        if (!stats.Running && stats.Error is not null)
        {
            _timer.Stop();
        }
    }

    /// <summary>Writes the core's battery save to disk, if the game has one.</summary>
    private void WriteBatterySave()
    {
        if (_saves is null || _session is null || _gameId == Guid.Empty)
        {
            return;
        }

        var battery = _session.ReadSaveRam();
        if (battery.Length > 0)
        {
            _saves.SaveBattery(_gameId, battery);
        }
    }

    private void OnSaveStateClicked(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_session is null || _saves is null || _gameId == Guid.Empty)
        {
            SaveText.Text = _stateNoneLabel;
            return;
        }

        var state = _session.SaveState();
        if (state is null)
        {
            SaveText.Text = string.Format(CultureInfo.CurrentCulture, _stateFailedLabel, _session.StateSize);
            return;
        }

        _saves.SaveState(_gameId, state, _slot);
        RefreshSlotLine();
        SaveText.Text = string.Format(
            CultureInfo.CurrentCulture,
            _stateSavedLabel,
            state.Length.ToString("N0", CultureInfo.CurrentCulture));
    }

    private void OnLoadStateClicked(object sender, System.Windows.RoutedEventArgs e)
    {
        if (_session is null || _saves is null || _gameId == Guid.Empty)
        {
            SaveText.Text = _stateNoneLabel;
            return;
        }

        var state = _saves.LoadState(_gameId, _slot);
        if (state is null)
        {
            SaveText.Text = _stateNoneLabel;
            return;
        }

        SaveText.Text = _session.LoadState(state) ? _stateLoadedLabel : _stateNoneLabel;
    }

    private void OnStopClicked(object sender, System.Windows.RoutedEventArgs e)
    {
        Shutdown();
        Stopped?.Invoke(this, EventArgs.Empty);
    }
}
