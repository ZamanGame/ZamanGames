namespace ZamanGames.Application.Emulation;

/// <summary>
/// Where a running core's sound goes. A session never plays audio itself: it hands the samples to
/// a receiver, which in the app is the audio output and in a test is a counter.
/// </summary>
public interface IAudioReceiver
{
    /// <summary>Interleaved stereo 16-bit frames from a core's batch callback.</summary>
    void Push(IntPtr interleavedStereo, int frames);

    /// <summary>One frame from a core that reports samples one at a time.</summary>
    void PushSample(short left, short right);
}
