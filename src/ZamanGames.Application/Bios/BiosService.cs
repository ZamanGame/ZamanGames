namespace ZamanGames.Application.Bios;

/// <summary>What the app can say about one system's firmware, from looking at the folder only.</summary>
public sealed record BiosStatus(
    string SystemSlug,
    string FolderPath,
    IReadOnlyList<string> Required,
    IReadOnlyList<string> Present,
    IReadOnlyList<string> Missing,
    bool AnyOf)
{
    /// <summary>Whether the system needs firmware at all.</summary>
    public bool NeedsBios => Required.Count > 0;

    /// <summary>Whether the files the core needs are all there.</summary>
    public bool Satisfied => NeedsBios && (AnyOf ? Present.Count > 0 : Missing.Count == 0);
}

/// <summary>
/// Looks for firmware in one folder per system under the app's data folder. It reads names only:
/// nothing is downloaded, nothing is copied, and a folder that does not exist is reported as
/// missing rather than created silently.
/// </summary>
public sealed class BiosService
{
    private readonly string _rootPath;

    public BiosService(string dataRoot) =>
        _rootPath = Path.Combine(dataRoot ?? string.Empty, "bios");

    /// <summary>Where a system's files belong: &lt;data&gt;/bios/&lt;system&gt;/.</summary>
    public string FolderFor(string systemSlug) => Path.Combine(_rootPath, systemSlug);

    public BiosStatus Check(string? systemSlug)
    {
        var slug = systemSlug?.Trim() ?? string.Empty;
        var required = BiosCatalog.For(slug);
        var folder = FolderFor(slug);

        if (required.Count == 0)
        {
            return new BiosStatus(slug, folder, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), false);
        }

        var present = new List<string>();
        var missing = new List<string>();

        foreach (var name in required)
        {
            // Case-insensitive on purpose: a file copied from anywhere may not match the core's
            // spelling exactly, and refusing it over case would be a puzzle, not a check.
            var match = Directory.Exists(folder)
                ? Directory.GetFiles(folder)
                    .FirstOrDefault(f => string.Equals(Path.GetFileName(f), name, StringComparison.OrdinalIgnoreCase))
                : null;

            if (match is null)
            {
                missing.Add(name);
            }
            else
            {
                present.Add(Path.GetFileName(match));
            }
        }

        return new BiosStatus(slug, folder, required, present, missing, BiosCatalog.AnyOf(slug));
    }
}
