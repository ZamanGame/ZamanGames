using System.IO;
using ZamanGames.Application.Emulation;
using Xunit;

namespace ZamanGames.Tests;

/// <summary>
/// The PlayStation firmware is placed by the app, not by the user. These check the copy is made
/// under the name the cores actually look for, and that a missing or empty bundle says so instead
/// of looking installed.
/// </summary>
public sealed class FirmwareServiceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "zaman-firmware-" + Guid.NewGuid().ToString("n"));

    public FirmwareServiceTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // A leftover directory in the temp folder is not a test failure.
        }
    }

    [Fact]
    public void Installs_the_bundle_under_the_name_the_cores_read()
    {
        var bundled = Path.Combine(_root, FirmwareService.BundledName);
        File.WriteAllBytes(bundled, new byte[512 * 1024]);
        var system = Path.Combine(_root, "system");

        var result = FirmwareService.Install(system, bundled);

        Assert.True(result.Installed);
        Assert.Equal("installed", result.Detail);
        Assert.Equal(512 * 1024, result.Bytes);
        Assert.Equal("OPENBIOS.BIN", Path.GetFileName(result.Path));
        Assert.True(File.Exists(Path.Combine(system, "OPENBIOS.BIN")));
    }

    [Fact]
    public void A_second_run_with_the_same_bundle_changes_nothing()
    {
        var bundled = Path.Combine(_root, FirmwareService.BundledName);
        File.WriteAllBytes(bundled, new byte[1024]);
        var system = Path.Combine(_root, "system");
        FirmwareService.Install(system, bundled);

        var again = FirmwareService.Install(system, bundled);

        Assert.False(again.Installed);
        Assert.Equal("already installed", again.Detail);
    }

    [Fact]
    public void Replaces_an_image_of_a_different_size()
    {
        var bundled = Path.Combine(_root, FirmwareService.BundledName);
        File.WriteAllBytes(bundled, new byte[2048]);
        var system = Path.Combine(_root, "system");
        Directory.CreateDirectory(system);
        File.WriteAllBytes(Path.Combine(system, FirmwareService.OpenBiosName), new byte[16]);

        var result = FirmwareService.Install(system, bundled);

        Assert.True(result.Installed);
        Assert.Equal(2048, new FileInfo(Path.Combine(system, FirmwareService.OpenBiosName)).Length);
    }

    [Fact]
    public void A_missing_bundle_is_reported_and_nothing_is_written()
    {
        var system = Path.Combine(_root, "system");

        var result = FirmwareService.Install(system, Path.Combine(_root, "absent", FirmwareService.BundledName));

        Assert.False(result.Installed);
        Assert.Equal("no bundled firmware next to the app", result.Detail);
        Assert.False(Directory.Exists(system));
    }

    [Fact]
    public void An_empty_bundle_is_not_installed()
    {
        var bundled = Path.Combine(_root, FirmwareService.BundledName);
        File.WriteAllBytes(bundled, Array.Empty<byte>());
        var system = Path.Combine(_root, "system");

        var result = FirmwareService.Install(system, bundled);

        Assert.False(result.Installed);
        Assert.Equal("the bundled firmware is empty", result.Detail);
    }
}
