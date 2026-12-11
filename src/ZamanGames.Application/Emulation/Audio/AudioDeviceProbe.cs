namespace ZamanGames.Application.Emulation.Audio;

/// <summary>What opening the sound device proved, without claiming anything about hearing it.</summary>
public sealed record AudioDeviceStatus(bool Probed, bool Opened, int SampleRate, string? Error)
{
    /// <summary>No factory was supplied, so nothing was tried: not a failure, not a pass.</summary>
    public static AudioDeviceStatus NotProbed { get; } = new(false, false, 0, null);
}

/// <summary>
/// Opens the sound device once and closes it. This proves the device accepts the format and a
/// rate; it does not prove that anyone hears anything, and it is reported that way.
/// </summary>
public static class AudioDeviceProbe
{
    public static AudioDeviceStatus Probe(IAudioSinkFactory? factory, int preferredRate = 48000)
    {
        if (factory is null)
        {
            return AudioDeviceStatus.NotProbed;
        }

        try
        {
            using var sink = factory.Create(preferredRate);
            if (!sink.Open(preferredRate))
            {
                return new AudioDeviceStatus(true, false, 0, sink.LastError ?? "the device refused to open");
            }

            return new AudioDeviceStatus(true, true, sink.SampleRate, null);
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or InvalidOperationException)
        {
            return new AudioDeviceStatus(true, false, 0, ex.Message);
        }
    }
}
