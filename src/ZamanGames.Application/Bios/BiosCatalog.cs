namespace ZamanGames.Application.Bios;

/// <summary>
/// The firmware files a system needs before a core can boot it. The names are the ones the cores
/// look for; the product never fetches them. A user brings their own, and the app says exactly
/// which names it is waiting for and where to put them.
/// </summary>
public static class BiosCatalog
{
    private static readonly Dictionary<string, string[]> Required = new(StringComparer.OrdinalIgnoreCase)
    {
        // Dreamcast is not here on purpose: Flycast emulates the BIOS in high level (HLE), and
        // CoreOptionDefaults turns that on, so the system runs with no external file at all. A user
        // who has the real files can still drop them in the folder; nothing requires them.

        // Beetle PSX accepts any one of the three region BIOS files.
        ["ps1"] = new[] { "scph5500.bin", "scph5501.bin", "scph5502.bin" },
    };

    /// <summary>The file names this system needs, or an empty list when it needs none.</summary>
    public static IReadOnlyList<string> For(string? systemSlug) =>
        systemSlug is not null && Required.TryGetValue(systemSlug.Trim(), out var files)
            ? files
            : Array.Empty<string>();

    /// <summary>Whether this system needs firmware at all.</summary>
    public static bool Requires(string? systemSlug) => For(systemSlug).Count > 0;

    /// <summary>
    /// Whether the files are alternatives rather than a set: PS1 works with any one region BIOS,
    /// Dreamcast needs both of its files.
    /// </summary>
    public static bool AnyOf(string? systemSlug) =>
        string.Equals(systemSlug?.Trim(), "ps1", StringComparison.OrdinalIgnoreCase);
}
