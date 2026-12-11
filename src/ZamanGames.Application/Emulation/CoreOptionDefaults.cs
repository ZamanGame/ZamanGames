namespace ZamanGames.Application.Emulation;

/// <summary>
/// The core options the product sets itself, so a user never has to open a core's settings to make
/// a game run. Each entry is a decision with a reason, not a preference: Flycast ships its HLE BIOS
/// switch off and expects a frontend to decide, and the owner's rule is that a core runs without an
/// external BIOS, so it is turned on here.
/// </summary>
public static class CoreOptionDefaults
{
    private static readonly Dictionary<string, (string Key, string Value)[]> Options =
        new(StringComparer.OrdinalIgnoreCase)
        {
            // Flycast: high-level emulation of the Dreamcast BIOS, so no external file is needed.
            // It is marked "restart required", which is why it is set before the core initialises.
            // The key is reicast_hle_bios, not flycast_hle_bios: the core's own option table uses the
            // older reicast_ prefix for every key, and an unknown key is silently ignored.
            // Threaded rendering off: with it on, the core draws on a thread of its own, and an OpenGL
            // context belongs to the thread that made it current. Our session reads the frame from the
            // thread that ran the core, so the drawing has to happen there too.
            ["flycast"] = new[]
            {
                ("reicast_hle_bios", "enabled"),
                ("reicast_threaded_rendering", "disabled"),
            },
        };

    /// <summary>The options to set for a core id, or an empty list when the core needs none.</summary>
    public static IReadOnlyList<(string Key, string Value)> For(string? coreId) =>
        coreId is not null && Options.TryGetValue(coreId.Trim(), out var pairs)
            ? pairs
            : Array.Empty<(string, string)>();

    /// <summary>Applies them to a session that has not started yet.</summary>
    public static void Apply(LibretroSession session, string? coreId)
    {
        ArgumentNullException.ThrowIfNull(session);

        foreach (var (key, value) in For(coreId))
        {
            session.SetCoreOption(key, value);
        }

        // ZAMAN_CORE_OPTION="key=value;key2=value2" overrides the product defaults for one run. It
        // exists so a check can ask a core to behave differently without a code change, which is how
        // a failure is narrowed down instead of guessed at.
        var overrides = Environment.GetEnvironmentVariable("ZAMAN_CORE_OPTION");
        if (string.IsNullOrWhiteSpace(overrides))
        {
            return;
        }

        foreach (var pair in overrides.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var split = pair.IndexOf('=', StringComparison.Ordinal);
            if (split <= 0 || split == pair.Length - 1)
            {
                continue;
            }

            session.SetCoreOption(pair[..split].Trim(), pair[(split + 1)..].Trim());
        }
    }

    /// <summary>"flycast_libretro.dll" becomes "flycast".</summary>
    public static string CoreIdFromPath(string corePath)
    {
        var name = Path.GetFileNameWithoutExtension(corePath);
        const string suffix = "_libretro";
        return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase) ? name[..^suffix.Length] : name;
    }
}
