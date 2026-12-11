namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// Binds keyboard keys to libretro joypad ids. Key names are plain strings ("Up", "Z",
/// "RightShift") so this layer carries no UI framework dependency: the window passes
/// <c>Key.ToString()</c> and the mapping stays testable without a window.
/// </summary>
public sealed class RetroPadKeyMap
{
    private readonly Dictionary<string, uint> _byKey;

    private RetroPadKeyMap(Dictionary<string, uint> byKey) => _byKey = byKey;

    /// <summary>How many keys are bound.</summary>
    public int Count => _byKey.Count;

    /// <summary>
    /// The default pad for one player: arrows for the d-pad, Z and X for B and A, A and S for Y and
    /// X, Enter and RightShift for start and select, Q and W for the shoulder buttons. It is the
    /// layout a player already knows from other emulators, and it is rebindable later.
    /// </summary>
    public static RetroPadKeyMap CreateDefault() => new(new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase)
    {
        ["Up"] = RetroJoypadId.Up,
        ["Down"] = RetroJoypadId.Down,
        ["Left"] = RetroJoypadId.Left,
        ["Right"] = RetroJoypadId.Right,
        ["Z"] = RetroJoypadId.B,
        ["X"] = RetroJoypadId.A,
        ["A"] = RetroJoypadId.Y,
        ["S"] = RetroJoypadId.X,
        ["Enter"] = RetroJoypadId.Start,
        ["RightShift"] = RetroJoypadId.Select,
        ["Q"] = RetroJoypadId.L,
        ["W"] = RetroJoypadId.R,
    });

    /// <summary>Builds a mapping from explicit pairs, for a test or a future rebinding screen.</summary>
    public static RetroPadKeyMap FromPairs(IEnumerable<KeyValuePair<string, uint>> pairs)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        var map = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in pairs)
        {
            map[pair.Key] = pair.Value;
        }

        return new RetroPadKeyMap(map);
    }

    /// <summary>Whether a key is bound to a button.</summary>
    public bool TryMap(string? keyName, out uint id)
    {
        if (string.IsNullOrEmpty(keyName))
        {
            id = 0;
            return false;
        }

        return _byKey.TryGetValue(keyName, out id);
    }

    /// <summary>The bound keys in libretro id order, as key/button pairs for a list on screen.</summary>
    public IReadOnlyList<KeyValuePair<string, uint>> Bindings =>
        _byKey.OrderBy(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).ToArray();
}
