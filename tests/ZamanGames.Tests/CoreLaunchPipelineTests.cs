using ZamanGames.Core.Contracts;
using ZamanGames.Core.Runtime;
using ZamanGames.Emulation.Adapters.Development;

namespace ZamanGames.Tests;

public sealed class CoreLaunchPipelineTests : IDisposable
{
    private readonly string _tempGame;

    public CoreLaunchPipelineTests()
    {
        _tempGame = Path.Combine(Path.GetTempPath(), $"zaman-{Guid.NewGuid():N}.testrom");
        File.WriteAllBytes(_tempGame, new byte[] { 1, 2, 3 });
    }

    public void Dispose() => File.Delete(_tempGame);

    private static ZamanCore BuildCore(ICoreRegistry registry) =>
        new(registry, (_, _) => Task.FromResult<ILaunchSession>(new TestLaunchSession()));

    private static LaunchRequest Request(string gamePath, string systemId = "test-system") =>
        new("game-1", gamePath, systemId, "default", Path.GetTempPath(), Path.GetTempPath(),
            new Dictionary<string, string>());

    [Fact]
    public void Contract_version_is_pinned()
    {
        Assert.Equal("1.0", CoreContract.Version);
        Assert.Equal(CoreContract.Version, BuildCore(new CoreRegistry()).ApiVersion);
    }

    [Fact]
    public void Registry_finds_cores_by_system()
    {
        var registry = new CoreRegistry();
        registry.Register(new TestCoreAdapter("ps1"));

        Assert.Single(registry.FindForSystem("ps1"));
        Assert.Empty(registry.FindForSystem("ps2"));
    }

    [Fact]
    public async Task Missing_game_file_fails_with_invalid_file()
    {
        var registry = new CoreRegistry();
        registry.Register(new TestCoreAdapter());

        var result = await BuildCore(registry).LaunchAsync(Request("/nonexistent/game.testrom"));

        Assert.False(result.Started);
        Assert.Equal(LaunchFailure.InvalidGameFile, result.Failure);
    }

    [Fact]
    public async Task Unknown_system_fails_without_a_core()
    {
        var registry = new CoreRegistry();
        registry.Register(new TestCoreAdapter("ps1"));

        var result = await BuildCore(registry).LaunchAsync(Request(_tempGame, "ps3"));

        Assert.False(result.Started);
        Assert.Equal(LaunchFailure.NoCompatibleCore, result.Failure);
    }

    [Fact]
    public async Task Healthy_core_reports_a_running_session()
    {
        var registry = new CoreRegistry();
        registry.Register(new TestCoreAdapter());

        var result = await BuildCore(registry).LaunchAsync(Request(_tempGame));

        Assert.True(result.Started);
        Assert.Equal(LaunchFailure.None, result.Failure);
        Assert.False(string.IsNullOrWhiteSpace(result.SessionId));
    }

    [Fact]
    public async Task Unhealthy_core_blocks_the_launch()
    {
        var registry = new CoreRegistry();
        registry.Register(new TestCoreAdapter(healthy: false));

        var result = await BuildCore(registry).LaunchAsync(Request(_tempGame));

        Assert.False(result.Started);
        Assert.Equal(LaunchFailure.CoreUnhealthy, result.Failure);
    }
}
