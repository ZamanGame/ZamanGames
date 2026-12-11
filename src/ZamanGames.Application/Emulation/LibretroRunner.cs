using System.Diagnostics;

namespace ZamanGames.Application.Emulation;

/// <summary>What a run loop has done so far, in numbers rather than adjectives.</summary>
public sealed record RunnerStats(
    bool Running,
    long Frames,
    TimeSpan Elapsed,
    double ActualFps,
    string? Error)
{
    /// <summary>How far the real rate is from the core's own rate, as a fraction.</summary>
    public static RunnerStats Idle { get; } = new(false, 0, TimeSpan.Zero, 0, null);
}

/// <summary>
/// Runs one frame at a time on its own thread, paced to the core's own frame rate. Without pacing a
/// headless loop runs thousands of frames a second, which is fine for a test and wrong for a game:
/// the sound is produced far faster than a device can play it and the picture has no rhythm. The
/// loop is a plain <see cref="Action"/> so it can be tested without a native core.
/// </summary>
public sealed class LibretroRunner : IDisposable
{
    /// <summary>The stack a core runs on. Generous on purpose: see where the thread is created.</summary>
    public const int CoreStackBytes = 16 * 1024 * 1024;

    private readonly Action _stepFrame;
    private readonly Action? _prepare;
    private double _targetFps;
    private readonly object _gate = new();

    private Thread? _thread;
    private volatile bool _running;
    private long _frames;
    private string? _error;
    private Stopwatch _clock = new();

    public LibretroRunner(Action stepFrame, double targetFps, Action? prepare = null)
    {
        _stepFrame = stepFrame ?? throw new ArgumentNullException(nameof(stepFrame));
        _prepare = prepare;
        if (targetFps <= 0 || double.IsNaN(targetFps) || double.IsInfinity(targetFps))
        {
            throw new ArgumentOutOfRangeException(nameof(targetFps), "a frame rate must be a positive number");
        }

        _targetFps = targetFps;
    }

    /// <summary>
    /// The rate the loop aims for: the core's own, never a guess. It is settable because the core is
    /// opened on the loop thread, so the rate it reports is only known after the loop has started.
    /// </summary>
    public double TargetFps
    {
        get => _targetFps;
        set
        {
            if (value <= 0 || double.IsNaN(value) || double.IsInfinity(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "a frame rate must be a positive number");
            }

            _targetFps = value;
        }
    }

    public bool IsRunning => _running;

    /// <summary>What the loop has actually done, including how far it drifted from the target.</summary>
    public RunnerStats Stats
    {
        get
        {
            var elapsed = _clock.Elapsed;
            var frames = Interlocked.Read(ref _frames);
            var fps = elapsed.TotalSeconds > 0.05 ? frames / elapsed.TotalSeconds : 0;
            return new RunnerStats(_running, frames, elapsed, fps, _error);
        }
    }

    /// <summary>Starts the loop. A second call while it runs does nothing.</summary>
    public void Start()
    {
        lock (_gate)
        {
            if (_running)
            {
                return;
            }

            _running = true;
            _error = null;
            _frames = 0;
            _clock = Stopwatch.StartNew();
            // A core gets the stack its thread was given, and a Dreamcast core boots a whole BIOS in
            // its own emulated CPU: on Windows the default 1 MB thread stack runs out during that
            // boot and the process dies with 0xC0000409, which is the same code a stack overflow
            // reports. Linux threads get 8 MB by default, which is why the same core ran there.
            _thread = new Thread(Loop, CoreStackBytes)
            {
                IsBackground = true,
                Name = "ZamanGames.RunLoop",
            };
            _thread.Start();
        }
    }

    /// <summary>Stops the loop and waits for the thread to leave the frame it is on.</summary>
    public void Stop()
    {
        Thread? thread;
        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            thread = _thread;
            _thread = null;
        }

        thread?.Join(TimeSpan.FromSeconds(2));
        _clock.Stop();
    }

    public void Dispose() => Stop();

    private void Loop()
    {
        // The core is opened here, on this thread, so the graphics context it is given belongs to the
        // thread that will drive it: a Win32 device context belongs to the thread that took it.
        if (_prepare is not null)
        {
            try
            {
                _prepare();
            }
            catch (Exception ex)
            {
                _error = ex.Message;
                _running = false;
                return;
            }
        }

        var nextFrameAt = 0.0;
        var clock = Stopwatch.StartNew();

        while (_running)
        {
            var frameInterval = 1.0 / _targetFps;
            try
            {
                _stepFrame();
            }
            catch (Exception ex)
            {
                // A core that throws in its own frame is a failed run, reported with its reason,
                // never a loop that keeps calling into a broken core.
                _error = ex.Message;
                _running = false;
                break;
            }

            Interlocked.Increment(ref _frames);

            nextFrameAt += frameInterval;
            var waitMs = (nextFrameAt - clock.Elapsed.TotalSeconds) * 1000.0;
            if (waitMs >= 2)
            {
                Thread.Sleep((int)waitMs);
            }
            else if (waitMs > 0)
            {
                Thread.SpinWait(200);
            }
            else if (waitMs < -1000)
            {
                // The machine cannot keep up: re-base the clock instead of sprinting to catch up
                // with a debt that will never be paid.
                nextFrameAt = clock.Elapsed.TotalSeconds;
            }
        }
    }
}
