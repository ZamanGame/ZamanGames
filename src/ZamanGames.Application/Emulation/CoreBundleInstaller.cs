namespace ZamanGames.Application.Emulation;

/// <summary>
/// Copies the cores that ship beside the executable into the folder the app reads them from. A
/// portable copy of the program has to play something on its first run, so the cores it was shipped
/// with are placed where the core host looks. A core that is already there is left alone: an updated
/// core the user installed must not be replaced by the older one in the package.
/// </summary>
public static class CoreBundleInstaller
{
    public sealed record Result(int Copied, int AlreadyPresent, int Skipped);

    public static Result Install(string bundledDirectory, string coresDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(bundledDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(coresDirectory);

        if (!Directory.Exists(bundledDirectory))
        {
            return new Result(0, 0, 0);
        }

        Directory.CreateDirectory(coresDirectory);
        var copied = 0;
        var present = 0;
        var skipped = 0;

        foreach (var source in Directory.GetFiles(bundledDirectory, "*_libretro.dll"))
        {
            var destination = Path.Combine(coresDirectory, Path.GetFileName(source));
            if (File.Exists(destination))
            {
                present++;
                continue;
            }

            try
            {
                File.Copy(source, destination);
                copied++;
            }
            catch (IOException)
            {
                skipped++;
            }
            catch (UnauthorizedAccessException)
            {
                skipped++;
            }
        }

        return new Result(copied, present, skipped);
    }
}
