using ZamanGames.Application.Bios;
using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

/// <summary>
/// The owner's rule is that a core runs without an external BIOS. Flycast ships its HLE BIOS switch
/// off, so the product turns it on itself; Dreamcast therefore asks the user for nothing.
/// </summary>
public sealed class CoreOptionDefaultsTests
{
    [Fact]
    public void Flycast_is_told_to_use_its_high_level_bios()
    {
        var options = CoreOptionDefaults.For("flycast");

        // The core's own option table uses the reicast_ prefix for every key; flycast_hle_bios is
        // not one of them and is silently ignored by the core.
        Assert.Contains(options, o => o.Key == "reicast_hle_bios" && o.Value == "enabled");
    }

    [Fact]
    public void A_core_with_no_defaults_gets_none()
    {
        Assert.Empty(CoreOptionDefaults.For("snes9x"));
        Assert.Empty(CoreOptionDefaults.For(null));
    }

    [Fact]
    public void The_core_id_comes_from_the_file_name()
    {
        Assert.Equal("flycast", CoreOptionDefaults.CoreIdFromPath("/cores/flycast_libretro.dll"));
        Assert.Equal("flycast", CoreOptionDefaults.CoreIdFromPath("/cores/flycast_libretro.so"));
    }

    [Fact]
    public void Dreamcast_asks_the_user_for_no_firmware()
    {
        Assert.False(BiosCatalog.Requires("dreamcast"));
        Assert.Empty(BiosCatalog.For("dreamcast"));
    }
}
