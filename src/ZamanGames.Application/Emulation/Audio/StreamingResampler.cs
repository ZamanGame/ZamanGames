namespace ZamanGames.Application.Emulation.Audio;

/// <summary>
/// Changes a stream's sample rate by linear interpolation, carrying the last frame of one batch
/// into the next so a batch boundary is not a click. A core that runs at 44100 and a device that
/// runs at 48000 is the normal case on Windows, so this is the path sound almost always takes.
/// </summary>
public sealed class StreamingResampler
{
    private short _previousLeft;
    private short _previousRight;
    private double _phase;
    private bool _primed;

    public StreamingResampler(int inputRate, int outputRate)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(inputRate);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(outputRate);
        InputRate = inputRate;
        OutputRate = outputRate;
        Step = (double)inputRate / outputRate;
    }

    public int InputRate { get; }

    public int OutputRate { get; }

    /// <summary>Input frames consumed per output frame; 1.0 means no rate change.</summary>
    public double Step { get; }

    /// <summary>Whether the rates match, in which case the samples pass through untouched.</summary>
    public bool IsPassThrough => InputRate == OutputRate;

    /// <summary>
    /// The largest number of output frames <see cref="Resample"/> can produce for this many input
    /// frames, so a caller can size its buffer once instead of guessing.
    /// </summary>
    public int MaxOutputFrames(int inputFrames) =>
        (int)Math.Ceiling((inputFrames * (double)OutputRate / InputRate)) + 2;

    /// <summary>Resamples interleaved stereo frames and returns how many were written.</summary>
    public int Resample(ReadOnlySpan<short> input, int inputFrames, Span<short> output)
    {
        if (inputFrames <= 0)
        {
            return 0;
        }

        if (IsPassThrough)
        {
            var count = Math.Min(inputFrames, output.Length / 2);
            input[..(count * 2)].CopyTo(output);
            return count;
        }

        var written = 0;
        for (var i = 0; i < inputFrames; i++)
        {
            short left = input[i * 2];
            short right = input[(i * 2) + 1];

            if (!_primed)
            {
                _previousLeft = left;
                _previousRight = right;
                _primed = true;
                continue;
            }

            while (_phase < 1.0)
            {
                if (written + 2 > output.Length)
                {
                    return written / 2;
                }

                output[written] = Lerp(_previousLeft, left, _phase);
                output[written + 1] = Lerp(_previousRight, right, _phase);
                written += 2;
                _phase += Step;
            }

            _phase -= 1.0;
            _previousLeft = left;
            _previousRight = right;
        }

        return written / 2;
    }

    /// <summary>Forgets the carried frame, for a restart.</summary>
    public void Reset()
    {
        _primed = false;
        _phase = 0;
        _previousLeft = 0;
        _previousRight = 0;
    }

    private static short Lerp(short from, short to, double position)
    {
        var value = from + ((to - from) * position);
        return (short)Math.Clamp(Math.Round(value), short.MinValue, short.MaxValue);
    }
}
