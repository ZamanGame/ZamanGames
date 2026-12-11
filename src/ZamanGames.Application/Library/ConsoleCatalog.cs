using ZamanGames.Database;
using ZamanGames.Domain.Entities;
using ZamanGames.Domain.Enums;

namespace ZamanGames.Application.Library;

/// <summary>
/// The systems the product knows about, with the order the owner asked for: Sony, Xbox, Nintendo,
/// Sega, Atari, then the rest. Statuses here are the product-wide starting point; a system only
/// becomes Supported after a real game runs through the pipeline.
/// </summary>
public static class ConsoleCatalog
{
    public static IReadOnlyList<ConsoleSystem> All() => new List<ConsoleSystem>
    {
        New("ps1", "PlayStation", "بلايستيشن", "Sony", 1),
        New("ps2", "PlayStation 2", "بلايستيشن 2", "Sony", 2),
        New("ps3", "PlayStation 3", "بلايستيشن 3", "Sony", 3, SupportStatus.InDevelopment),
        New("psp", "PlayStation Portable", "بلايستيشن بورتبل", "Sony", 4),
        New("vita", "PlayStation Vita", "بلايستيشن فيتا", "Sony", 5, SupportStatus.Planned),

        New("xbox", "Xbox", "إكس بوكس", "Microsoft", 10, SupportStatus.Planned),
        New("xbox360", "Xbox 360", "إكس بوكس 360", "Microsoft", 11, SupportStatus.Planned),

        New("nes", "Nintendo Entertainment System", "نينتندو", "Nintendo", 20),
        New("snes", "Super Nintendo", "سوبر نينتندو", "Nintendo", 21),
        New("n64", "Nintendo 64", "نينتندو 64", "Nintendo", 22),
        New("gamecube", "GameCube", "جيم كيوب", "Nintendo", 23, SupportStatus.Planned),
        New("wii", "Wii", "وي", "Nintendo", 24, SupportStatus.Planned),
        New("wiiu", "Wii U", "وي يو", "Nintendo", 25, SupportStatus.Planned),
        New("gb", "Game Boy", "جيم بوي", "Nintendo", 26),
        New("gbc", "Game Boy Color", "جيم بوي كولور", "Nintendo", 27),
        New("gba", "Game Boy Advance", "جيم بوي أدفانس", "Nintendo", 28),
        New("nds", "Nintendo DS", "نينتندو دي إس", "Nintendo", 29, SupportStatus.Planned),
        New("3ds", "Nintendo 3DS", "نينتندو 3 دي إس", "Nintendo", 30, SupportStatus.Planned),

        New("mastersystem", "Master System", "ماستر سيستم", "Sega", 40),
        New("genesis", "Mega Drive / Genesis", "ميجا درايف", "Sega", 41),
        New("segacd", "Sega CD", "سيجا سي دي", "Sega", 42, SupportStatus.Planned),
        New("sega32x", "32X", "32 إكس", "Sega", 43, SupportStatus.Planned),
        New("saturn", "Saturn", "سيجا ساترن", "Sega", 44, SupportStatus.Planned),
        New("dreamcast", "Dreamcast", "دريم كاست", "Sega", 45, SupportStatus.InDevelopment),

        New("atari2600", "Atari 2600", "أتاري 2600", "Atari", 50, SupportStatus.Planned),
        New("atari5200", "Atari 5200", "أتاري 5200", "Atari", 51, SupportStatus.Planned),
        New("atari7800", "Atari 7800", "أتاري 7800", "Atari", 52, SupportStatus.Planned),
        New("lynx", "Atari Lynx", "أتاري لينكس", "Atari", 53, SupportStatus.Planned),

        New("pcengine", "PC Engine / TurboGrafx-16", "بي سي إنجن", "NEC", 60, SupportStatus.Planned),
        New("supergrafx", "SuperGrafx", "سوبر جرافكس", "NEC", 61, SupportStatus.Planned),
        New("pcfx", "PC-FX", "بي سي إف إكس", "NEC", 62, SupportStatus.Planned),

        New("neogeo", "Neo Geo", "نيو جيو", "SNK", 70, SupportStatus.Planned),
        New("neogeocd", "Neo Geo CD", "نيو جيو سي دي", "SNK", 71, SupportStatus.Planned),
        New("neogeopocket", "Neo Geo Pocket", "نيو جيو بوكيت", "SNK", 72, SupportStatus.Planned),

        New("arcade", "Arcade", "أركيد", "Arcade", 80),

        New("c64", "Commodore 64", "كومودور 64", "Commodore", 90, SupportStatus.Planned),
        New("amiga", "Amiga", "أميجا", "Commodore", 91, SupportStatus.Planned),
        New("zxspectrum", "ZX Spectrum", "زد إكس سبكتروم", "Sinclair", 92, SupportStatus.Planned),
        New("msx", "MSX", "إم إس إكس", "ASCII", 93, SupportStatus.Planned),
        New("dos", "DOS", "دوس", "PC", 94, SupportStatus.Planned),
    };

    /// <summary>Inserts any missing system. Idempotent: running it twice adds nothing.</summary>
    public static int Seed(ZamanDbContext db)
    {
        ArgumentNullException.ThrowIfNull(db);

        var existing = db.ConsoleSystems.Select(c => c.Slug).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;

        foreach (var system in All())
        {
            if (existing.Contains(system.Slug))
            {
                continue;
            }

            db.ConsoleSystems.Add(system);
            added++;
        }

        if (added > 0)
        {
            db.SaveChanges();
        }

        return added;
    }

    private static ConsoleSystem New(
        string slug,
        string nameEn,
        string nameAr,
        string manufacturer,
        int sortOrder,
        SupportStatus status = SupportStatus.Planned) =>
        new()
        {
            Slug = slug,
            NameEn = nameEn,
            NameAr = nameAr,
            Manufacturer = manufacturer,
            SortOrder = sortOrder,
            SupportStatus = status,
        };
}
