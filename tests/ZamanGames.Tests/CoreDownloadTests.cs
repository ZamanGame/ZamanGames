using System.IO.Compression;
using System.Net;
using System.Net.Http;
using ZamanGames.Application.Downloads;

namespace ZamanGames.Tests;

/// <summary>
/// A core download has to end as a loadable file in the cores folder. These tests run the real queue
/// against a stub server, so the byte path and the unpack step are both exercised.
/// </summary>
public sealed class CoreDownloadTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-core-{Guid.NewGuid():N}");

    public CoreDownloadTests() => Directory.CreateDirectory(_root);

    public void Dispose() => TempFiles.DeleteDirectory(_root);

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly byte[] _payload;

        public StubHandler(byte[] payload) => _payload = payload;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(_payload),
            });
    }

    private static byte[] ZipWith(string entryName, string contents)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry(entryName);
            using var stream = entry.Open();
            var bytes = System.Text.Encoding.UTF8.GetBytes(contents);
            stream.Write(bytes, 0, bytes.Length);
        }

        return buffer.ToArray();
    }

    private async Task<DownloadItem> RunAsync(string coreSlug, byte[] payload)
    {
        var downloadRoot = Path.Combine(_root, "downloads");
        var coresRoot = Path.Combine(_root, "cores");
        using var queue = new DownloadQueue(downloadRoot, new StubHandler(payload));
        var service = new CoreDownloadService(queue, coresRoot);
        var item = service.EnqueueCore(coreSlug);

        for (var i = 0; i < 200 && item.State is DownloadState.Queued or DownloadState.Running; i++)
        {
            await Task.Delay(25);
        }

        Assert.Equal(DownloadState.Done, item.State);
        var outcome = service.Install(item);
        Assert.Equal(CoreInstallResult.Installed, outcome.Result);
        Assert.NotNull(outcome.CorePath);
        Assert.True(File.Exists(outcome.CorePath));
        Assert.Equal(Path.Combine(coresRoot, $"{coreSlug}_libretro.dll"), outcome.CorePath);
        return item;
    }

    [Fact]
    public async Task A_downloaded_core_archive_ends_up_as_a_library_in_the_cores_folder()
    {
        await RunAsync("snes9x", ZipWith("snes9x_libretro.dll", "not really a dll"));
    }

    [Fact]
    public void The_url_and_file_name_are_the_ones_the_buildbot_serves()
    {
        Assert.Equal(
            "https://buildbot.libretro.com/nightly/windows/x86_64/latest/mgba_libretro.dll.zip",
            CoreDownloadService.UrlFor("mgba"));
        Assert.Equal("mgba_libretro.dll.zip", CoreDownloadService.ArchiveNameFor("mgba"));
    }

    [Fact]
    public void An_archive_without_a_library_installs_nothing_and_says_so()
    {
        var downloadRoot = Path.Combine(_root, "downloads2");
        var coresRoot = Path.Combine(_root, "cores2");
        Directory.CreateDirectory(downloadRoot);
        var archivePath = Path.Combine(downloadRoot, "broken_libretro.dll.zip");
        File.WriteAllBytes(archivePath, ZipWith("readme.txt", "nothing here"));

        using var queue = new DownloadQueue(downloadRoot, new StubHandler(Array.Empty<byte>()));
        var service = new CoreDownloadService(queue, coresRoot);
        var item = new DownloadItem { Url = "x", FileName = "broken_libretro.dll.zip", TargetPath = archivePath };

        var outcome = service.Install(item);

        Assert.Equal(CoreInstallResult.NoCoreInArchive, outcome.Result);
        Assert.False(Directory.Exists(coresRoot) && Directory.EnumerateFiles(coresRoot).Any());
    }
}
