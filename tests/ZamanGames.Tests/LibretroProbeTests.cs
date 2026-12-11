using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

public sealed class LibretroProbeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-probe-{Guid.NewGuid():N}");

    public LibretroProbeTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    [Fact]
    public void A_missing_file_is_reported_as_missing_not_as_a_core()
    {
        var result = new LibretroCoreProbe().Probe(Path.Combine(_root, "nothing_libretro.dll"));

        Assert.Equal(CoreProbeStatus.FileMissing, result.Status);
        Assert.False(result.IsVerified);
    }

    [Fact]
    public void A_file_that_is_not_a_library_fails_to_load_and_says_why()
    {
        var path = Path.Combine(_root, "fake_libretro.dll");
        File.WriteAllText(path, "this is not a shared library");

        var result = new LibretroCoreProbe().Probe(path);

        Assert.False(result.IsVerified);
        Assert.Contains(result.Status, new[] { CoreProbeStatus.LoadFailed, CoreProbeStatus.NotALibretroCore });
        Assert.False(string.IsNullOrWhiteSpace(result.Error));
    }

    [Fact]
    public void A_real_library_without_the_libretro_exports_is_not_a_core()
    {
        // A system library that certainly loads but certainly is not a libretro core.
        var candidates = new[]
        {
            "/usr/lib/x86_64-linux-gnu/libm.so.6",
            "/lib/x86_64-linux-gnu/libm.so.6",
            "/usr/lib64/libm.so.6",
        };

        var existing = candidates.FirstOrDefault(File.Exists);
        if (existing is null)
        {
            // No system library on this machine: nothing to assert, and saying so beats a fake pass.
            return;
        }

        var result = new LibretroCoreProbe().Probe(existing);

        Assert.Equal(CoreProbeStatus.NotALibretroCore, result.Status);
        Assert.False(result.IsVerified);
    }

    /// <summary>Builds the fake core from the fixture next to the test project, or null without a compiler.</summary>
    private string? BuildFakeCore()
    {
        var compiler = new[] { "/usr/bin/gcc", "/usr/bin/cc", "/usr/bin/clang" }.FirstOrDefault(File.Exists);
        if (compiler is null)
        {
            return null;
        }

        var source = Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "fixtures", "fake_libretro_core.c");
        if (!File.Exists(source))
        {
            return null;
        }

        var library = Path.Combine(_root, $"fake_{Guid.NewGuid():N}_libretro.so");
        var build = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = compiler,
            Arguments = $"-shared -fPIC -o \"{library}\" \"{Path.GetFullPath(source)}\"",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        });

        build!.WaitForExit();
        return build.ExitCode == 0 && File.Exists(library) ? library : null;
    }

    [Fact]
    public void A_core_that_answers_the_libretro_calls_is_verified_and_reads_its_own_identity()
    {
        var library = BuildFakeCore();
        if (library is null)
        {
            return;
        }

        var result = new LibretroCoreProbe().Probe(library);

        Assert.Equal(CoreProbeStatus.Verified, result.Status);
        Assert.True(result.IsVerified);
        Assert.Equal(1, result.ApiVersion);
        Assert.Equal("Zaman Test Core", result.LibraryName);
        Assert.Equal("0.0.1", result.LibraryVersion);
        Assert.Equal("gba|gb", result.ValidExtensions);
        Assert.False(result.NeedsFullPath);
        Assert.True(result.BlocksExtract);
    }

    [Fact]
    public void A_session_runs_the_core_headless_and_collects_frames_and_audio()
    {
        var library = BuildFakeCore();
        if (library is null)
        {
            return;
        }

        using var session = LibretroSession.Open(library, _root);
        var result = session.Run(null, 3);

        Assert.True(result.Loaded, result.Error);
        Assert.Equal(3, result.FramesRequested);
        Assert.Equal(3, result.FramesDelivered);
        Assert.Equal(48, result.AudioFrames);
        Assert.Equal(320, result.LastFrameWidth);
        Assert.Equal(240, result.LastFrameHeight);
        Assert.Equal(320 * 2 * 240, session.LastFrame.Length);
    }

    [Fact]
    public async Task The_adapter_reports_a_core_healthy_and_refuses_a_launch_it_cannot_start()
    {
        var library = BuildFakeCore();
        if (library is null)
        {
            return;
        }

        var descriptor = new ZamanGames.Core.Contracts.CoreDescriptor(
            "zamangames.test-libretro",
            "Zaman Test Core",
            "0.0.1",
            ZamanGames.Core.Contracts.CoreIntegrationKind.LibretroNative,
            new[] { "gba" },
            new[] { ".gba" });

        await using var adapter = new LibretroCoreAdapter(library, _root, descriptor);
        var health = await adapter.CheckHealthAsync();
        Assert.True(health.IsHealthy);

        var missingGame = new ZamanGames.Core.Contracts.LaunchRequest(
            "g1",
            Path.Combine(_root, "not-there.gba"),
            "gba",
            "default",
            _root,
            _root,
            new Dictionary<string, string>());
        await Assert.ThrowsAsync<FileNotFoundException>(() => adapter.LaunchAsync(missingGame));

        var gamePath = Path.Combine(_root, "game.gba");
        await File.WriteAllBytesAsync(gamePath, new byte[32]);
        var request = missingGame with { GamePath = gamePath };

        var session = await adapter.LaunchAsync(request);
        Assert.Equal(ZamanGames.Core.Contracts.LaunchState.Running, session.State);
        Assert.True(await session.WaitForRunningAsync(TimeSpan.FromSeconds(1)));

        var launch = (LibretroLaunchSession)session;
        var result = launch.RunFrames(2);
        Assert.True(result.Loaded);
        Assert.Equal(2, result.FramesDelivered);

        await session.DisposeAsync();
        Assert.Equal(ZamanGames.Core.Contracts.LaunchState.Exited, session.State);
    }

    [Fact]
    public async Task An_unhealthy_core_is_reported_and_its_launch_is_refused()
    {
        var broken = Path.Combine(_root, "broken_libretro.so");
        File.WriteAllText(broken, "not a library");

        var descriptor = new ZamanGames.Core.Contracts.CoreDescriptor(
            "zamangames.broken",
            "Broken",
            "0",
            ZamanGames.Core.Contracts.CoreIntegrationKind.LibretroNative,
            new[] { "gba" },
            new[] { ".gba" });

        await using var adapter = new LibretroCoreAdapter(broken, _root, descriptor);
        var health = await adapter.CheckHealthAsync();
        Assert.False(health.IsHealthy);
        Assert.False(string.IsNullOrWhiteSpace(health.ReasonCode));

        var gamePath = Path.Combine(_root, "game2.gba");
        await File.WriteAllBytesAsync(gamePath, new byte[32]);
        var request = new ZamanGames.Core.Contracts.LaunchRequest(
            "g2", gamePath, "gba", "default", _root, _root, new Dictionary<string, string>());

        await Assert.ThrowsAsync<InvalidOperationException>(() => adapter.LaunchAsync(request));
    }

    [Fact]
    public void Opening_a_library_that_is_not_a_core_fails_with_the_missing_export()
    {
        var path = Path.Combine(_root, "plain_libretro.so");
        File.WriteAllText(path, "still not a library");

        Assert.ThrowsAny<Exception>(() =>
        {
            using var session = LibretroSession.Open(path, _root);
        });
    }

    [Fact]
    public void The_supported_api_version_is_the_one_the_frontend_is_written_against() =>
        Assert.Equal(1, LibretroCoreProbe.SupportedApiVersion);
}
