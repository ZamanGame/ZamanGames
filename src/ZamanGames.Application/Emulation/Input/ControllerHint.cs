namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// Names the keyboard hint that matches the buttons a system actually has. "Z and X and A and S"
/// is a keyboard layout; a Mega Drive player wants to read A, B and C, and the keys that press
/// them. The key names here are the ones <see cref="RetroPadKeyMap.CreateDefault"/> binds.
/// </summary>
public static class ControllerHint
{
    /// <summary>The localisation key for this system's hint, or the general one when unknown.</summary>
    public static string KeyFor(string? systemSlug) => systemSlug?.Trim().ToLowerInvariant() switch
    {
        // RetroPad B/A/Y reach the Mega Drive's A/B/C, so Z presses A, X presses B and A presses C.
        "genesis" or "mastersystem" or "segacd" or "sega32x" => "play.hint.sega",
        "snes" => "play.hint.snes",
        "nes" or "gb" or "gbc" or "gba" or "nds" or "atari2600" or "atari5200" or "atari7800" => "play.hint.nintendo",
        _ => "play.hint",
    };
}
