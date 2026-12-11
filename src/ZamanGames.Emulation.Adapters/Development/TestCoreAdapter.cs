using ZamanGames.Core.Contracts;

namespace ZamanGames.Emulation.Adapters.Development;

/// <summary>
/// DEVELOPMENT/TEST COMPONENT - NOT AN EMULATOR.
/// It exists so the launch pipeline and the frontend can be exercised before any
/// real engine is integrated. It never loads a game, never renders and never
/// produces audio. It is reported to the UI with <see cref="CoreIntegrationKind.TestAdapter"/>
/// so it can be labelled as a test core. Never ship it as a supported engine.
/// </summary>
public sealed class TestCoreAdapter : ICoreAdapter
{
    private readonly bool _healthy;

    public TestCoreAdapter(string systemId = "test-system", bool healthy = true)
    {
        _healthy = healthy;
        Descriptor = new CoreDescriptor(
            CoreId: "zamangames.test-adapter",
            DisplayName: "Test Adapter (development only)",
            Version: "0.1.0",
            Kind: CoreIntegrationKind.TestAdapter,
            SystemIds: new[] { systemId },
            FileExtensions: new[] { ".testrom" },
            LicenseName: "MIT");
    }

    public CoreDescriptor Descriptor { get; }

    public Task<CoreHealth> CheckHealthAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(_healthy
            ? new CoreHealth(true)
            : new CoreHealth(false, "TEST_ADAPTER_UNHEALTHY", "Adapter configured as unhealthy."));

    public Task<ILaunchSession> LaunchAsync(LaunchRequest request, CancellationToken cancellationToken = default) =>
        Task.FromResult<ILaunchSession>(new TestLaunchSession());

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
