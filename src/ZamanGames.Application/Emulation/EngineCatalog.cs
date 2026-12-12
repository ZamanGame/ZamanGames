namespace ZamanGames.Application.Emulation;

/// <summary>
/// The engines this version targets, with the licence each one carries and how it is meant to run.
/// The list is the product's own decision (docs/EMULATOR_INTEGRATION.md); what is on this machine is
/// measured separately, so a row can never claim an engine that is not here.
/// </summary>
public static class EngineCatalog
{
    public sealed record Engine(string Id, string Name, string Licence, bool RunsAsOwnApplication, string CoreFile);

    public static readonly Engine[] All =
    {
        new("flycast", "Flycast", "GPL-2.0", false, "flycast_libretro.dll"),
        new("mednafen_psx", "Beetle PSX", "GPL-2.0", false, "mednafen_psx_libretro.dll"),
        new("snes9x", "Snes9x", "Snes9x licence (non-commercial)", false, "snes9x_libretro.dll"),
        new("mgba", "mGBA", "MPL-2.0", false, "mgba_libretro.dll"),
        new("fceumm", "FCEUmm", "GPL-2.0", false, "fceumm_libretro.dll"),
        new("genesis_plus_gx", "Genesis Plus GX", "Genesis Plus GX licence (non-commercial)", false, "genesis_plus_gx_libretro.dll"),
        new("pcsx2", "PCSX2", "GPL-3.0", true, "pcsx2.exe"),
        new("ppsspp", "PPSSPP", "GPL-2.0", true, "PPSSPPWindows64.exe"),
        new("rpcs3", "RPCS3", "GPL-2.0", true, "rpcs3.exe"),
        new("mame", "MAME", "GPL-2.0", true, "mame.exe"),
    };
}
