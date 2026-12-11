namespace ZamanGames.Application.Emulation.Audio;

/// <summary>
/// The hand-off between a core that produces samples and an output thread that consumes them.
/// One producer, one consumer, interleaved stereo 16-bit frames, no lock: the producer owns the
/// write counter, the consumer owns the read counter, and each publishes its own with a volatile
/// write, so a core that runs ahead of the sound card loses the oldest frames instead of blocking
/// the emulation thread or growing without limit.
/// </summary>
public sealed class AudioRingBuffer
{
    private readonly short[] _samples;
    private readonly int _capacityFrames;
    private long _written;
    private long _read;
    private long _droppedFrames;

    public AudioRingBuffer(int capacityFrames = 8192)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacityFrames, 2);
        _capacityFrames = capacityFrames;
        _samples = new short[capacityFrames * 2];
    }

    /// <summary>How many frames the buffer can hold.</summary>
    public int CapacityFrames => _capacityFrames;

    /// <summary>Frames waiting to be played.</summary>
    public int Available
    {
        get
        {
            var written = Volatile.Read(ref _written);
            var read = Volatile.Read(ref _read);
            return (int)Math.Clamp(written - read, 0, _capacityFrames);
        }
    }

    /// <summary>Frames the producer had to throw away because the consumer was behind.</summary>
    public long DroppedFrames => Volatile.Read(ref _droppedFrames);

    /// <summary>Writes interleaved stereo frames and returns how many were taken.</summary>
    public int Write(ReadOnlySpan<short> interleavedStereo, int frames)
    {
        if (frames <= 0)
        {
            return 0;
        }

        var written = _written;
        var read = Volatile.Read(ref _read);
        var free = _capacityFrames - (int)(written - read);
        if (free <= 0)
        {
            Interlocked.Add(ref _droppedFrames, frames);
            return 0;
        }

        var take = Math.Min(frames, free);
        if (take < frames)
        {
            Interlocked.Add(ref _droppedFrames, frames - take);
        }

        for (var i = 0; i < take; i++)
        {
            var slot = (int)((written + i) % _capacityFrames) * 2;
            _samples[slot] = interleavedStereo[i * 2];
            _samples[slot + 1] = interleavedStereo[(i * 2) + 1];
        }

        Volatile.Write(ref _written, written + take);
        return take;
    }

    /// <summary>Reads up to <paramref name="frames"/> frames into an interleaved stereo span.</summary>
    public int Read(Span<short> destination, int frames)
    {
        if (frames <= 0)
        {
            return 0;
        }

        var read = _read;
        var written = Volatile.Read(ref _written);
        var available = (int)Math.Clamp(written - read, 0, _capacityFrames);
        var take = Math.Min(frames, available);
        if (take == 0)
        {
            return 0;
        }

        for (var i = 0; i < take; i++)
        {
            var slot = (int)((read + i) % _capacityFrames) * 2;
            destination[i * 2] = _samples[slot];
            destination[(i * 2) + 1] = _samples[slot + 1];
        }

        Volatile.Write(ref _read, read + take);
        return take;
    }

    /// <summary>Drops everything waiting, for a stop or a rewind.</summary>
    public void Clear()
    {
        Volatile.Write(ref _read, Volatile.Read(ref _written));
    }
}
