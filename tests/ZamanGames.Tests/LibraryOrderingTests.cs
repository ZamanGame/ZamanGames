using ZamanGames.Application.Library;

namespace ZamanGames.Tests;

public sealed class LibraryOrderingTests
{
    private static ScannedGame Game(string title, string? console) =>
        new($"/games/{title}.iso", title, "iso", 1024, console, $"fp-{title}");

    private static readonly ScannedGame[] Sample =
    {
        Game("Crash Bandicoot", "ps1"),
        Game("Pokemon Emerald", "gba"),
        Game("God of War III", "ps3"),
    };

    [Fact]
    public void TitleAscending_OrdersByTitle()
    {
        var titles = LibraryOrdering.Apply(Sample, LibrarySort.TitleAscending).Select(g => g.Title).ToArray();

        Assert.Equal(new[] { "Crash Bandicoot", "God of War III", "Pokemon Emerald" }, titles);
    }

    [Fact]
    public void TitleDescending_ReversesTheOrder()
    {
        var titles = LibraryOrdering.Apply(Sample, LibrarySort.TitleDescending).Select(g => g.Title).ToArray();

        Assert.Equal(new[] { "Pokemon Emerald", "God of War III", "Crash Bandicoot" }, titles);
    }

    [Fact]
    public void Console_GroupsByConsoleThenTitle_AndKeepsGamesWithoutConsoleLast()
    {
        var games = new[]
        {
            Game("Zeta", null),
            Game("Metal Gear Solid", "ps1"),
            Game("Advance Wars", "gba"),
            Game("Alpha", "ps1"),
        };

        var ordered = LibraryOrdering.Apply(games, LibrarySort.Console).ToArray();

        Assert.Equal(new[] { "Advance Wars", "Alpha", "Metal Gear Solid", "Zeta" }, ordered.Select(g => g.Title));
        Assert.Null(ordered[^1].ConsoleSlug);
    }

    [Fact]
    public void Ordering_DoesNotDropOrDuplicateRows()
    {
        foreach (var sort in Enum.GetValues<LibrarySort>())
        {
            var ordered = LibraryOrdering.Apply(Sample, sort).ToArray();

            Assert.Equal(Sample.Length, ordered.Length);
            Assert.Equal(Sample.OrderBy(g => g.Fingerprint).Select(g => g.Fingerprint),
                ordered.OrderBy(g => g.Fingerprint).Select(g => g.Fingerprint));
        }
    }
}
