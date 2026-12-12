using System.IO;

namespace ZamanGames.Application.Emulation;

/// <summary>
/// Puts the PlayStation firmware where a core looks for it. The project never ships or downloads
/// Sony's firmware; the image is OpenBIOS, a free reimplementation built from source in the project's
/// own workflow. Beetle PSX looks for it by name in the session's system directory, so the copy is
/// made under that name and the user never has to place a file anywhere.
/// </summary>
public static class FirmwareService
{
    /// <summary>The name the PlayStation cores look for, exactly as their own binaries spell it.</summary>
    public const string OpenBiosName = "OPENBIOS.BIN";

    /// <summary>The name the build produces, and the name it is shipped under.</summary>
    public const string BundledName = "openbios.bin";

    public readonly record struct Result(bool Installed, string Path, long Bytes, string Detail);

    /// <summary>
    /// Copies a bundled OpenBIOS image into the system directory if it is not already there in the
    /// same size. Returns what happened, so the log says whether PS1 has firmware on this machine.
    /// </summary>
    public static Result Install(string systemDirectory, string bundledPath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(systemDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(bundledPath);

        var target = Path.Combine(systemDirectory, OpenBiosName);

        if (!File.Exists(bundledPath))
        {
            return new Result(false, target, 0, "no bundled firmware next to the app");
        }

        try
        {
            var bundledBytes = new FileInfo(bundledPath).Length;
            if (bundledBytes == 0)
            {
                return new Result(false, target, 0, "the bundled firmware is empty");
            }

            if (File.Exists(target) && new FileInfo(target).Length == bundledBytes)
            {
                return new Result(false, target, bundledBytes, "already installed");
            }

            Directory.CreateDirectory(systemDirectory);
            File.Copy(bundledPath, target, overwrite: true);
            return new Result(true, target, bundledBytes, "installed");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new Result(false, target, 0, $"could not install: {ex.Message}");
        }
    }
}
