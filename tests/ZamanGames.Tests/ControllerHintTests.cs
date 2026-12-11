using ZamanGames.Application.Emulation.Input;

namespace ZamanGames.Tests;

/// <summary>
/// The hint under a game names the buttons that system has. A Mega Drive pad has A, B and C, and
/// the hint says which key presses each one instead of listing the keyboard and leaving the player
/// to guess.
/// </summary>
public sealed class ControllerHintTests
{
    [Theory]
    [InlineData("genesis", "play.hint.sega")]
    [InlineData("mastersystem", "play.hint.sega")]
    [InlineData("snes", "play.hint.snes")]
    [InlineData("nes", "play.hint.nintendo")]
    [InlineData("gb", "play.hint.nintendo")]
    [InlineData("gba", "play.hint.nintendo")]
    public void A_system_gets_the_hint_for_its_own_buttons(string slug, string expected)
    {
        Assert.Equal(expected, ControllerHint.KeyFor(slug));
    }

    [Theory]
    [InlineData("ps1")]
    [InlineData("arcade")]
    [InlineData(null)]
    [InlineData("  ")]
    public void A_system_without_its_own_hint_falls_back_to_the_general_one(string? slug)
    {
        Assert.Equal("play.hint", ControllerHint.KeyFor(slug));
    }
}
