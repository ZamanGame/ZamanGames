using System.IO.Compression;

namespace ZamanGames.Application.Downloads;

public enum CoreInstallResult
{
    Installed = 0,
    NoCoreInArchive = 1,
    ArchiveUnreadable = 2,
    MissingFile = 3,
}

public sealed record CoreInstallOutcome(CoreInstallResult Result, string? CorePath, string? Detail);

/// <summary>
/// Takes a core from the download queue to a file the runtime can load. The queue owns the bytes; this
/// owns the last step, which is unpacking the archive and putting the library where the core host looks
/// for it. Nothing here invents a core: if the archive holds no library, it says so and installs nothing.
/// </summary>
public sealed class CoreDownloadService
{
    /// <summary>Where the nightly Windows builds of every libretro core live.</summary>
    public const string BuildbotRoot = "https://buildbot.libretro.com/nightly/windows/x86_64/latest";

    private readonly DownloadQueue _queue;
    private readonly string _coresRoot;

    public CoreDownloadService(DownloadQueue queue, string coresRoot)
    {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _coresRoot = coresRoot ?? throw new ArgumentNullException(nameof(coresRoot));
    }

    public static string UrlFor(string coreSlug) => $"{BuildbotRoot}/{coreSlug}_libretro.dll.zip";

    public static string ArchiveNameFor(string coreSlug) => $"{coreSlug}_libretro.dll.zip";

    /// <summary>Puts a core's archive on the queue. The queue reports progress; this only names it.</summary>
    public DownloadItem EnqueueCore(string coreSlug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(coreSlug);
        return _queue.Enqueue(UrlFor(coreSlug), ArchiveNameFor(coreSlug));
    }

    /// <summary>
    /// Unpacks a finished download into the cores folder. The first library in the archive wins, and a
    /// file that is already there is replaced - an update is the same operation as an install.
    /// </summary>
    public CoreInstallOutcome Install(DownloadItem item)
    {
        ArgumentNullException.ThrowIfNull(item);

        if (!File.Exists(item.TargetPath))
        {
            return new CoreInstallOutcome(CoreInstallResult.MissingFile, null, item.TargetPath);
        }

        try
        {
            Directory.CreateDirectory(_coresRoot);
            using var archive = ZipFile.OpenRead(item.TargetPath);

            var entry = archive.Entries.FirstOrDefault(e =>
                e.Name.EndsWith("_libretro.dll", StringComparison.OrdinalIgnoreCase) ||
                e.Name.EndsWith(".dll", StringComparison.OrdinalIgnoreCase));

            if (entry is null)
            {
                return new CoreInstallOutcome(CoreInstallResult.NoCoreInArchive, null, item.FileName);
            }

            var destination = Path.Combine(_coresRoot, Path.GetFileName(entry.Name));
            entry.ExtractToFile(destination, overwrite: true);
            return new CoreInstallOutcome(CoreInstallResult.Installed, destination, entry.Name);
        }
        catch (InvalidDataException ex)
        {
            return new CoreInstallOutcome(CoreInstallResult.ArchiveUnreadable, null, ex.Message);
        }
        catch (IOException ex)
        {
            return new CoreInstallOutcome(CoreInstallResult.ArchiveUnreadable, null, ex.Message);
        }
    }
}
