using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

/// <summary>
/// A portable copy has to arrive with cores it can use, and must never overwrite a core the user
/// updated afterwards.
/// </summary>
public sealed class CoreBundleInstallerTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-bundle-{Guid.NewGuid():N}");

    public CoreBundleInstallerTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void The_shipped_cores_are_copied_once_and_a_newer_one_is_left_alone()
    {
        var bundled = Path.Combine(_root, "bundled");
        var cores = Path.Combine(_root, "cores");
        Directory.CreateDirectory(bundled);
        File.WriteAllText(Path.Combine(bundled, "fceumm_libretro.dll"), "shipped");
        File.WriteAllText(Path.Combine(bundled, "mgba_libretro.dll"), "shipped");

        var first = CoreBundleInstaller.Install(bundled, cores);
        Assert.Equal(2, first.Copied);
        Assert.Equal(0, first.AlreadyPresent);

        // The user replaces one of them with a newer build.
        File.WriteAllText(Path.Combine(cores, "fceumm_libretro.dll"), "newer");

        var second = CoreBundleInstaller.Install(bundled, cores);
        Assert.Equal(0, second.Copied);
        Assert.Equal(2, second.AlreadyPresent);
        Assert.Equal("newer", File.ReadAllText(Path.Combine(cores, "fceumm_libretro.dll")));
    }

    [Fact]
    public void A_package_without_a_cores_folder_installs_nothing_and_does_not_throw()
    {
        var result = CoreBundleInstaller.Install(Path.Combine(_root, "absent"), Path.Combine(_root, "cores"));

        Assert.Equal(0, result.Copied);
        Assert.False(Directory.Exists(Path.Combine(_root, "cores")));
    }
}
