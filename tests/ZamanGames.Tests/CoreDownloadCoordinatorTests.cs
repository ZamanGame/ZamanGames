using System.IO.Compression;
using System.Net;
using System.Net.Http;
using ZamanGames.Application.Downloads;

namespace ZamanGames.Tests;

/// <summary>
/// Asking for a core has to end with a file the core host can load, and the end has to be reported.
/// </summary>
public sealed class CoreDownloadCoordinatorTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"zaman-coord-{Guid.NewGuid():N}");

    public CoreDownloadCoordinatorTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly byte[] _payload;

        public StubHandler(byte[] payload) => _payload = payload;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(_payload) });
    }

    /// <summary>
    /// Holds the response until the test lets go, so cancelling lands while the download is still in
    /// flight. Without this the empty payload finished before Cancel could run, and the test passed or
    /// failed depending on the scheduler.
    /// </summary>
    private sealed class GatedHandler : HttpMessageHandler
    {
        public TaskCompletionSource Gate { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Gate.Task.WaitAsync(cancellationToken).ConfigureAwait(false);
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(Array.Empty<byte>()) };
        }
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

    [Fact]
    public async Task A_finished_download_ends_as_a_core_file_and_reports_where_it_landed()
    {
        var cores = Path.Combine(_root, "cores");
        using var queue = new DownloadQueue(Path.Combine(_root, "downloads"), new StubHandler(ZipWith("mgba_libretro.dll", "binary")));
        using var coordinator = new CoreDownloadCoordinator(queue, new CoreDownloadService(queue, cores));

        var reported = new TaskCompletionSource<CoreDownloadEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        coordinator.Finished += e => reported.TrySetResult(e);

        coordinator.Enqueue("mgba");

        var done = await reported.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal("mgba", done.CoreSlug);
        Assert.Equal(DownloadState.Done, done.State);
        Assert.NotNull(done.CorePath);
        Assert.True(File.Exists(done.CorePath));
        Assert.Equal(Path.Combine(cores, "mgba_libretro.dll"), done.CorePath);
    }

    [Fact]
    public async Task A_failed_download_reports_the_failure_and_installs_nothing()
    {
        var cores = Path.Combine(_root, "cores2");
        using var handler = new GatedHandler();
        using var queue = new DownloadQueue(Path.Combine(_root, "downloads2"), handler);
        using var coordinator = new CoreDownloadCoordinator(queue, new CoreDownloadService(queue, cores));

        var reported = new TaskCompletionSource<CoreDownloadEvent>(TaskCreationOptions.RunContinuationsAsynchronously);
        coordinator.Finished += e => reported.TrySetResult(e);

        var item = coordinator.Enqueue("fceumm");
        var started = DateTime.UtcNow;
        while (item.State != DownloadState.Running && DateTime.UtcNow - started < TimeSpan.FromSeconds(10))
        {
            await Task.Delay(10);
        }

        Assert.Equal(DownloadState.Running, item.State);
        queue.Cancel(item.Id);

        var ended = await reported.Task.WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(DownloadState.Cancelled, ended.State);
        Assert.Null(ended.CorePath);
        Assert.False(Directory.Exists(cores) && Directory.EnumerateFiles(cores).Any());
    }
}
