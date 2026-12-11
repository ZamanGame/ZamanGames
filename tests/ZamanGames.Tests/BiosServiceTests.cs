using ZamanGames.Application.Bios;

namespace ZamanGames.Tests;

/// <summary>
/// Firmware is the user's file to bring. The app's job is to look in one folder, say exactly which
/// names are missing, and never fetch anything itself.
/// </summary>
public sealed class BiosServiceTests
{
    [Fact]
    public void Playstation_names_the_region_files_it_accepts()
    {
        Assert.Equal(new[] { "scph5500.bin", "scph5501.bin", "scph5502.bin" }, BiosCatalog.For("ps1"));
        Assert.True(BiosCatalog.Requires("ps1"));
    }

    [Fact]
    public void A_system_with_no_firmware_needs_none()
    {
        Assert.False(BiosCatalog.Requires("snes"));
        Assert.Empty(BiosCatalog.For("snes"));
    }

    [Fact]
    public void A_missing_folder_reports_every_name_and_the_folder_to_use()
    {
        var root = NewRoot();
        try
        {
            var status = new BiosService(root).Check("ps1");

            Assert.True(status.NeedsBios);
            Assert.False(status.Satisfied);
            Assert.Equal(3, status.Missing.Count);
            Assert.Equal(Path.Combine(root, "bios", "ps1"), status.FolderPath);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void Files_in_the_folder_are_found_even_when_the_case_differs()
    {
        var root = NewRoot();
        try
        {
            var folder = Path.Combine(root, "bios", "ps1");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "SCPH5501.BIN"), new byte[16]);
            File.WriteAllBytes(Path.Combine(folder, "scph5502.bin"), new byte[16]);

            var status = new BiosService(root).Check("ps1");

            Assert.True(status.Satisfied, "two of the three region files are there");
            Assert.Equal(2, status.Present.Count);
            Assert.Equal(new[] { "scph5500.bin" }, status.Missing);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void One_region_file_is_enough_for_playstation()
    {
        var root = NewRoot();
        try
        {
            var folder = Path.Combine(root, "bios", "ps1");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "scph5501.bin"), new byte[16]);

            var status = new BiosService(root).Check("ps1");

            Assert.True(status.Satisfied, "any one region BIOS is enough");
            Assert.Equal(2, status.Missing.Count);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void A_folder_with_no_region_file_is_not_satisfied()
    {
        var root = NewRoot();
        try
        {
            var folder = Path.Combine(root, "bios", "ps1");
            Directory.CreateDirectory(folder);
            File.WriteAllBytes(Path.Combine(folder, "readme.txt"), new byte[16]);

            var status = new BiosService(root).Check("ps1");

            Assert.False(status.Satisfied);
            Assert.Equal(3, status.Missing.Count);
        }
        finally
        {
            Directory.Delete(root, true);
        }
    }

    private static string NewRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"zaman-bios-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }
}
