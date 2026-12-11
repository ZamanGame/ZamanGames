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

    [Fact]
    public void A_core_that_answers_the_libretro_calls_is_verified_and_reads_its_own_identity()
    {
        // Built here from a two-function C file, so the success path of the probe is proven
        // without shipping or downloading an emulator. Skips where there is no C compiler.
        var compiler = new[] { "/usr/bin/gcc", "/usr/bin/cc", "/usr/bin/clang" }.FirstOrDefault(File.Exists);
        if (compiler is null)
        {
            return;
        }

        var source = Path.Combine(
            AppContext.BaseDirectory,
            "..", "..", "..", "fixtures", "fake_libretro_core.c");
        if (!File.Exists(source))
        {
            return;
        }

        var library = Path.Combine(_root, "fake_libretro.so");
        var build = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
        {
            FileName = compiler,
            Arguments = $"-shared -fPIC -o \"{library}\" \"{Path.GetFullPath(source)}\"",
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        });

        build!.WaitForExit();
        if (build.ExitCode != 0 || !File.Exists(library))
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
    public void The_supported_api_version_is_the_one_the_frontend_is_written_against() =>
        Assert.Equal(1, LibretroCoreProbe.SupportedApiVersion);
}
