using System.Net;
using System.Net.Http;
using System.Text;
using ZamanGames.Application.Downloads;
using Xunit;

namespace ZamanGames.Tests;

/// <summary>
/// The download queue must never be silent and never leave a half file behind: a queued item says it
/// is queued, a finished one is the whole file, and a cancelled one leaves nothing that looks like a
/// finished download.
/// </summary>
public sealed class DownloadQueueTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "zaman-dl-" + Guid.NewGuid().ToString("n"));

    public DownloadQueueTests() => Directory.CreateDirectory(_root);

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
            // Leftovers in the temp folder are not a test failure.
        }
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly byte[] _payload;
        private readonly HttpStatusCode _status;
        private readonly TimeSpan _delay;

        public StubHandler(byte[] payload, HttpStatusCode status = HttpStatusCode.OK, TimeSpan delay = default)
        {
            _payload = payload;
            _status = status;
            _delay = delay;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (_delay > TimeSpan.Zero)
            {
                await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
            }

            var response = new HttpResponseMessage(_status);
            if (_status == HttpStatusCode.OK)
            {
                response.Content = new ByteArrayContent(_payload);
                response.Content.Headers.ContentLength = _payload.Length;
            }

            return response;
        }
    }

    private async Task WaitForStateAsync(DownloadQueue queue, DownloadItem item, DownloadState state, int timeoutMs = 5000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (DateTime.UtcNow < deadline)
        {
            if (item.State == state)
            {
                return;
            }

            await Task.Delay(20).ConfigureAwait(false);
        }

        Assert.Fail($"item stayed {item.State}, expected {state}");
    }

    [Fact]
    public async Task A_download_finishes_with_the_whole_file_on_disk()
    {
        var payload = Encoding.ASCII.GetBytes(new string('x', 5000));
        using var queue = new DownloadQueue(_root, new StubHandler(payload));

        var item = queue.Enqueue("https://example.invalid/core.dll", "core.dll");
        await WaitForStateAsync(queue, item, DownloadState.Done);

        Assert.Equal(5000, item.BytesReceived);
        Assert.Equal(5000, item.TotalBytes);
        Assert.Equal(1.0, item.Progress);
        Assert.True(File.Exists(Path.Combine(_root, "core.dll")));
        Assert.Equal(5000, new FileInfo(Path.Combine(_root, "core.dll")).Length);
        Assert.False(File.Exists(Path.Combine(_root, "core.dll.part")));
    }

    [Fact]
    public async Task A_failing_response_is_reported_with_its_reason_and_leaves_no_file()
    {
        using var queue = new DownloadQueue(_root, new StubHandler(Array.Empty<byte>(), HttpStatusCode.NotFound));

        var item = queue.Enqueue("https://example.invalid/missing.dll", "missing.dll");
        await WaitForStateAsync(queue, item, DownloadState.Failed);

        Assert.NotNull(item.Error);
        Assert.False(File.Exists(Path.Combine(_root, "missing.dll")));
        Assert.False(File.Exists(Path.Combine(_root, "missing.dll.part")));
    }

    [Fact]
    public async Task Cancelling_a_running_download_leaves_nothing_behind()
    {
        var payload = Encoding.ASCII.GetBytes(new string('y', 4096));
        using var queue = new DownloadQueue(_root, new StubHandler(payload, HttpStatusCode.OK, TimeSpan.FromMilliseconds(400)));

        var item = queue.Enqueue("https://example.invalid/slow.dll", "slow.dll");
        queue.Cancel(item.Id);
        await WaitForStateAsync(queue, item, DownloadState.Cancelled);

        Assert.False(File.Exists(Path.Combine(_root, "slow.dll")));
        Assert.False(File.Exists(Path.Combine(_root, "slow.dll.part")));
    }

    [Fact]
    public void A_new_item_is_listed_immediately_as_queued()
    {
        using var queue = new DownloadQueue(_root, new StubHandler(Encoding.ASCII.GetBytes("abc"), HttpStatusCode.OK, TimeSpan.FromMilliseconds(300)));

        var item = queue.Enqueue("https://example.invalid/a.bin", "a.bin");

        Assert.Contains(queue.Items, i => i.Id == item.Id);
        Assert.NotEqual(DownloadState.Done, item.State);
    }
}
