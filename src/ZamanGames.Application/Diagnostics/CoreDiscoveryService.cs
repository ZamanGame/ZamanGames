using System.Security.Cryptography;

namespace ZamanGames.Application.Diagnostics;

/// <summary>One libretro core file found on disk, with what the app can honestly say about it.</summary>
public sealed record DiscoveredCore(
    string CoreId,
    string FileName,
    string Path,
    long SizeBytes,
    string Sha256,
    string DisplayName,
    IReadOnlyList<string> SystemSlugs,
    bool IsKnown);

/// <summary>What one pass over a cores folder found.</summary>
public sealed record CoreDiscoveryReport(
    string RootPath,
    bool RootExists,
    IReadOnlyList<DiscoveredCore> Cores,
    IReadOnlyList<string> UnknownFiles)
{
    public int KnownCount => Cores.Count(c => c.IsKnown);
}

/// <summary>
/// Finds libretro cores in a folder. Nothing here loads or runs a core: the app records what is
/// on disk, hashes it, and says whether it recognises the core name. A core only becomes usable
/// when the libretro bridge probes its ABI, which is a later phase, so discovery never claims a
/// core works.
/// </summary>
public sealed class CoreDiscoveryService
{
    private static readonly string[] Extensions = { ".dll", ".so", ".dylib" };

    /// <summary>
    /// Core ids the project knows, with the systems each one serves. The table follows
    /// docs/EMULATOR_INTEGRATION.md; an id that is missing here is still discovered, just
    /// reported as unknown instead of guessed.
    /// </summary>
    private static readonly Dictionary<string, (string Display, string[] Systems)> Known =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["mgba"] = ("mGBA", new[] { "gb", "gbc", "gba" }),
            ["mesen"] = ("Mesen", new[] { "nes" }),
            ["fceumm"] = ("FCEUmm", new[] { "nes" }),
            ["nestopia"] = ("Nestopia", new[] { "nes" }),
            ["snes9x"] = ("Snes9x", new[] { "snes" }),
            ["snes9x2010"] = ("Snes9x 2010", new[] { "snes" }),
            ["beetle_snes"] = ("Beetle SNES", new[] { "snes" }),
            ["bsnes"] = ("bsnes", new[] { "snes" }),
            ["gambatte"] = ("Gambatte", new[] { "gb", "gbc" }),
            ["sameboy"] = ("SameBoy", new[] { "gb", "gbc" }),
            ["gearboy"] = ("Gearboy", new[] { "gb", "gbc" }),
            ["picodrive"] = ("PicoDrive", new[] { "genesis", "mastersystem", "sega32x" }),
            ["stella"] = ("Stella", new[] { "atari2600" }),
            ["stella2014"] = ("Stella 2014", new[] { "atari2600" }),
            ["handy"] = ("Handy", new[] { "lynx" }),
            ["prosystem"] = ("ProSystem", new[] { "atari7800" }),
            ["beetle_pce"] = ("Beetle PCE", new[] { "pcengine", "supergrafx" }),
            ["beetle_pce_fast"] = ("Beetle PCE Fast", new[] { "pcengine" }),
            ["mednafen_ngp"] = ("Mednafen NGP", new[] { "neogeopocket" }),
            ["melonds"] = ("melonDS", new[] { "nds" }),
            ["desmume"] = ("DeSmuME", new[] { "nds" }),
            ["dolphin"] = ("Dolphin", new[] { "gamecube", "wii" }),
            ["citra"] = ("Citra", new[] { "3ds" }),
            ["kronos"] = ("Kronos", new[] { "saturn" }),
            ["yabause"] = ("Yabause", new[] { "saturn" }),
            ["bluemsx"] = ("blueMSX", new[] { "msx" }),
            ["vice_x64"] = ("VICE x64", new[] { "c64" }),
            ["puae"] = ("PUAE", new[] { "amiga" }),
            ["dosbox_pure"] = ("DOSBox Pure", new[] { "dos" }),
            ["fbneo"] = ("FinalBurn Neo", new[] { "arcade", "neogeo" }),
            ["geolith"] = ("Geolith", new[] { "neogeo" }),
            ["beetle_psx"] = ("Beetle PSX", new[] { "ps1" }),
            ["beetle_psx_hw"] = ("Beetle PSX HW", new[] { "ps1" }),
            ["pcsx2"] = ("PCSX2", new[] { "ps2" }),
            ["rpcs3"] = ("RPCS3", new[] { "ps3" }),
            ["ppsspp"] = ("PPSSPP", new[] { "psp" }),
            ["mupen64plus_next"] = ("Mupen64Plus-Next", new[] { "n64" }),
            ["genesis_plus_gx"] = ("Genesis Plus GX", new[] { "mastersystem", "genesis", "segacd" }),
            ["flycast"] = ("Flycast", new[] { "dreamcast" }),
            ["mame"] = ("MAME", new[] { "arcade" }),
            ["mame2003_plus"] = ("MAME 2003-Plus", new[] { "arcade" }),
        };

    /// <summary>The consoles a known core can run, by core id. Empty for a core this build does not know.</summary>
    public static IReadOnlyList<string> SystemsFor(string? coreId) =>
        !string.IsNullOrWhiteSpace(coreId) && Known.TryGetValue(coreId, out var entry)
            ? entry.Systems
            : Array.Empty<string>();

    public async Task<CoreDiscoveryReport> DiscoverAsync(
        string rootPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(rootPath) || !Directory.Exists(rootPath))
        {
            return new CoreDiscoveryReport(rootPath ?? string.Empty, false, Array.Empty<DiscoveredCore>(), Array.Empty<string>());
        }

        var cores = new List<DiscoveredCore>();
        var unknown = new List<string>();

        foreach (var file in Directory.EnumerateFiles(rootPath, "*", SearchOption.TopDirectoryOnly))
        {
            cancellationToken.ThrowIfCancellationRequested();

            var extension = Path.GetExtension(file);
            if (!Extensions.Contains(extension, StringComparer.OrdinalIgnoreCase))
            {
                continue;
            }

            var fileName = Path.GetFileName(file);
            var coreId = CoreIdFromFileName(fileName);
            if (coreId is null)
            {
                // A library file that is not a libretro core is named, not silently ignored.
                unknown.Add(fileName);
                continue;
            }

            var info = new FileInfo(file);
            var hash = await HashAsync(file, cancellationToken).ConfigureAwait(false);
            var known = Known.TryGetValue(coreId, out var entry);

            cores.Add(new DiscoveredCore(
                coreId,
                fileName,
                info.FullName,
                info.Length,
                hash,
                known ? entry.Display : coreId,
                known ? entry.Systems : Array.Empty<string>(),
                known));
        }

        return new CoreDiscoveryReport(
            rootPath,
            true,
            cores.OrderBy(c => c.DisplayName, StringComparer.OrdinalIgnoreCase).ToList(),
            unknown.OrderBy(n => n, StringComparer.OrdinalIgnoreCase).ToList());
    }

    /// <summary>"mgba_libretro.dll" becomes "mgba"; anything else returns null.</summary>
    public static string? CoreIdFromFileName(string fileName)
    {
        var name = Path.GetFileNameWithoutExtension(fileName);
        const string suffix = "_libretro";
        return name.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)
            ? name[..^suffix.Length]
            : null;
    }

    private static async Task<string> HashAsync(string path, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(path);
        var hash = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexString(hash).ToLowerInvariant();
    }
}
