namespace ZamanGames.Application.Emulation.Audio;

/// <summary>
/// Where played samples go. A sink is opened at one rate and stays there for the run; it reports
/// whether it really opened instead of failing silently, because "sound is on" must be a fact.
/// </summary>
public interface IAudioSink : IDisposable
{
    bool IsOpen { get; }

    /// <summary>The rate the device accepted, or 0 when it never opened.</summary>
    int SampleRate { get; }

    /// <summary>Why the device refused, when it did.</summary>
    string? LastError { get; }

    /// <summary>Frames the device has taken from us.</summary>
    long FramesPlayed { get; }

    /// <summary>Opens the device at a rate; false means the device refused and the reason is set.</summary>
    bool Open(int sampleRate);

    /// <summary>Hands over interleaved stereo frames and returns how many were taken.</summary>
    int Write(ReadOnlySpan<short> interleavedStereo, int frames);
}

/// <summary>Creates a sink at a rate. The Windows implementation lives in the app project.</summary>
public interface IAudioSinkFactory
{
    IAudioSink Create(int sampleRate);
}

/// <summary>
/// A sink that opens and swallows samples. It is what a headless run and a machine without an
/// audio device get: the pipeline still runs and still counts, and nothing pretends to be heard.
/// </summary>
public sealed class NullAudioSink : IAudioSink
{
    private long _framesPlayed;

    public bool IsOpen { get; private set; }

    public int SampleRate { get; private set; }

    public string? LastError => null;

    public long FramesPlayed => Volatile.Read(ref _framesPlayed);

    public bool Open(int sampleRate)
    {
        SampleRate = sampleRate;
        IsOpen = true;
        return true;
    }

    public int Write(ReadOnlySpan<short> interleavedStereo, int frames)
    {
        if (frames > 0)
        {
            Interlocked.Add(ref _framesPlayed, frames);
        }

        return frames;
    }

    public void Dispose() => IsOpen = false;
}
