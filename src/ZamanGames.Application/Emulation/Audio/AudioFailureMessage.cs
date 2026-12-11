namespace ZamanGames.Application.Emulation.Audio;

/// <summary>
/// The two ways sound can be missing, as one place both the sink and the screen agree on. "No
/// device on this machine" is the machine's state; anything else is a failure to open a device that
/// exists. A screen that says the same sentence for both is the reason this type exists.
/// </summary>
public static class AudioFailureMessage
{
    /// <summary>The machine reports no audio device at all.</summary>
    public const string NoDevice = "no audio device";

    /// <summary>Whether this failure means the machine has nothing to play through.</summary>
    public static bool IsNoDevice(string? error) =>
        string.Equals(error, NoDevice, StringComparison.Ordinal);
}
