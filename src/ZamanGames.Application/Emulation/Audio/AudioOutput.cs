using System.Diagnostics;
using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation.Audio;

/// <summary>What the audio path did during a run, in numbers rather than adjectives.</summary>
public sealed record AudioOutputStats(
    bool DeviceOpen,
    int CoreSampleRate,
    int DeviceSampleRate,
    long FramesReceived,
    long FramesPlayed,
    long FramesDropped,
    long Underruns,
    string? Error)
{
    /// <summary>Whether a device is open and samples actually reached it.</summary>
    public bool IsAudible => DeviceOpen && FramesPlayed > 0;
}

/// <summary>
/// The audio path of a running core: the core pushes interleaved stereo frames, a drain thread
/// resamples them to the device rate and hands them to a sink. The core's thread never blocks on
/// the device; if the device falls behind, the oldest samples are dropped and counted, so a slow
/// sound card costs sound, never frames of emulation.
/// </summary>
public sealed class AudioOutput : IAudioReceiver, IDisposable
{
    private const int ChunkMilliseconds = 10;

    private readonly AudioRingBuffer _ring;
    private readonly object _gate = new();

    private IAudioSink? _sink;
    private StreamingResampler? _resampler;
    private Thread? _drain;
    private volatile bool _running;
    private long _framesReceived;
    private long _framesPlayed;
    private long _underruns;
    private string? _error;

    public AudioOutput(int capacityFrames = 8192) => _ring = new AudioRingBuffer(capacityFrames);

    /// <summary>The rate the core produces at, once started.</summary>
    public int CoreSampleRate { get; private set; }

    /// <summary>The rate the device accepted, once started.</summary>
    public int DeviceSampleRate { get; private set; }

    /// <summary>Whether a device is open and the drain thread is running.</summary>
    public bool IsRunning => _running && _sink is { IsOpen: true };

    /// <summary>Why the device could not be opened, when it could not.</summary>
    public string? Error => _error;

    public AudioOutputStats Stats => new(
        _sink is { IsOpen: true },
        CoreSampleRate,
        DeviceSampleRate,
        Interlocked.Read(ref _framesReceived),
        Interlocked.Read(ref _framesPlayed),
        _ring.DroppedFrames,
        Interlocked.Read(ref _underruns),
        _error);

    /// <summary>
    /// Opens a sink and starts draining. A sink that refuses is reported and the output stays
    /// closed: a run with no sound device still runs, it just does not claim to have sound.
    /// </summary>
    public bool Start(IAudioSink sink, int coreSampleRate)
    {
        ArgumentNullException.ThrowIfNull(sink);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(coreSampleRate);

        lock (_gate)
        {
            if (_running)
            {
                return true;
            }

            _sink = sink;
            CoreSampleRate = coreSampleRate;
            if (!sink.Open(coreSampleRate))
            {
                DeviceSampleRate = 0;
                _error = sink.LastError ?? "the audio device refused to open";
                return false;
            }

            DeviceSampleRate = sink.SampleRate;
            _resampler = new StreamingResampler(CoreSampleRate, DeviceSampleRate);
            _running = true;
            _drain = new Thread(DrainLoop)
            {
                IsBackground = true,
                Name = "ZamanGames.Audio",
            };
            _drain.Start();
            return true;
        }
    }

    /// <summary>Adds one frame from a core that reports samples one at a time.</summary>
    public void PushSample(short left, short right)
    {
        Span<short> frame = stackalloc short[2];
        frame[0] = left;
        frame[1] = right;
        Push(frame, 1);
    }

    /// <summary>Adds interleaved stereo frames straight from a core's callback buffer.</summary>
    public void Push(IntPtr interleavedStereo, int frames)
    {
        if (frames <= 0 || interleavedStereo == IntPtr.Zero)
        {
            return;
        }

        var scratch = new short[frames * 2];
        Marshal.Copy(interleavedStereo, scratch, 0, frames * 2);
        Push(scratch, frames);
    }

    /// <summary>Adds interleaved stereo frames.</summary>
    public void Push(ReadOnlySpan<short> interleavedStereo, int frames)
    {
        if (frames <= 0)
        {
            return;
        }

        Interlocked.Add(ref _framesReceived, frames);
        _ring.Write(interleavedStereo, frames);
    }

    /// <summary>Stops the drain thread and closes the device.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (!_running)
            {
                return;
            }

            _running = false;
            var drain = _drain;
            _drain = null;
            drain?.Join(TimeSpan.FromSeconds(2));
            _sink?.Dispose();
        }
    }

    public void Dispose()
    {
        Stop();
        _ring.Clear();
    }

    private void DrainLoop()
    {
        var chunkFrames = Math.Max(64, DeviceSampleRate * ChunkMilliseconds / 1000);
        var input = new short[chunkFrames * 2];
        var output = new short[(_resampler?.MaxOutputFrames(chunkFrames) ?? (chunkFrames * 2)) * 2];
        var clock = Stopwatch.StartNew();
        long played = 0;

        while (_running)
        {
            var read = _ring.Read(input, chunkFrames);
            if (read == 0)
            {
                Interlocked.Increment(ref _underruns);
                Thread.Sleep(2);
                continue;
            }

            var sink = _sink;
            var resampler = _resampler;
            if (sink is null || resampler is null)
            {
                return;
            }

            var produced = resampler.Resample(input, read, output);
            if (produced > 0)
            {
                var written = sink.Write(output, produced);
                played += written;
                Interlocked.Add(ref _framesPlayed, written);
            }

            // Pace to real time so a sink that returns instantly (a null sink, a device with a big
            // buffer) does not turn the drain thread into a busy loop.
            var target = played * 1000.0 / DeviceSampleRate;
            var ahead = target - clock.Elapsed.TotalMilliseconds;
            if (ahead > 1)
            {
                Thread.Sleep((int)Math.Min(ahead, 50));
            }
        }
    }
}
