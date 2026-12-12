using System.Collections.Concurrent;
using System.Net.Http;

namespace ZamanGames.Application.Downloads;

public enum DownloadState { Queued, Running, Done, Failed, Cancelled }

/// <summary>One download: what was asked for, how far it got, and what happened in the end.</summary>
public sealed class DownloadItem
{
    public Guid Id { get; } = Guid.NewGuid();
    public required string Url { get; init; }
    public required string FileName { get; init; }
    public required string TargetPath { get; init; }
    public DownloadState State { get; internal set; } = DownloadState.Queued;
    public long BytesReceived { get; internal set; }
    public long? TotalBytes { get; internal set; }
    public string? Error { get; internal set; }
    public DateTimeOffset StartedAt { get; internal set; }
    public DateTimeOffset? FinishedAt { get; internal set; }

    /// <summary>0 to 1, or null while the server has not said how large the file is.</summary>
    public double? Progress => TotalBytes is > 0 ? Math.Clamp((double)BytesReceived / TotalBytes.Value, 0, 1) : null;
}

/// <summary>
/// Downloads one file at a time and reports what it is doing. Nothing is silent: a queued item shows
/// as queued, a running one reports bytes as they arrive, and a failure keeps the reason. Cancelling
/// removes the partial file, because a half file that looks like a whole one is worse than none.
/// </summary>
public sealed class DownloadQueue : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _root;
    private readonly ConcurrentQueue<DownloadItem> _pending = new();
    private readonly List<DownloadItem> _items = new();
    private readonly Dictionary<Guid, CancellationTokenSource> _cancellations = new();
    private readonly object _gate = new();
    private readonly SemaphoreSlim _signal = new(0);
    private readonly Task _worker;
    private bool _disposed;

    public DownloadQueue(string root, HttpMessageHandler? handler = null)
    {
        _root = root ?? throw new ArgumentNullException(nameof(root));
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        Directory.CreateDirectory(_root);
        _worker = Task.Run(ProcessAsync);
    }

    /// <summary>Raised whenever an item's state or byte count changes, so a screen can redraw.</summary>
    public event Action? Changed;

    public IReadOnlyList<DownloadItem> Items
    {
        get
        {
            lock (_gate)
            {
                return _items.ToList();
            }
        }
    }

    public DownloadItem Enqueue(string url, string fileName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(url);
        ArgumentException.ThrowIfNullOrWhiteSpace(fileName);

        var item = new DownloadItem
        {
            Url = url,
            FileName = Path.GetFileName(fileName),
            TargetPath = Path.Combine(_root, Path.GetFileName(fileName)),
        };

        lock (_gate)
        {
            _items.Add(item);
        }

        _pending.Enqueue(item);
        _signal.Release();
        Changed?.Invoke();
        return item;
    }

    public void Cancel(Guid id)
    {
        lock (_gate)
        {
            if (_cancellations.TryGetValue(id, out var source))
            {
                source.Cancel();
            }

            var item = _items.FirstOrDefault(i => i.Id == id);
            if (item is { State: DownloadState.Queued })
            {
                item.State = DownloadState.Cancelled;
                item.FinishedAt = DateTimeOffset.UtcNow;
            }
        }

        Changed?.Invoke();
    }

    private async Task ProcessAsync()
    {
        while (!_disposed)
        {
            await _signal.WaitAsync().ConfigureAwait(false);
            if (!_pending.TryDequeue(out var item))
            {
                continue;
            }

            using var cancellation = new CancellationTokenSource();
            lock (_gate)
            {
                if (item.State == DownloadState.Cancelled)
                {
                    continue;
                }

                _cancellations[item.Id] = cancellation;
                item.State = DownloadState.Running;
                item.StartedAt = DateTimeOffset.UtcNow;
            }

            Changed?.Invoke();

            try
            {
                using var response = await _http
                    .GetAsync(item.Url, HttpCompletionOption.ResponseHeadersRead, cancellation.Token)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();

                lock (_gate)
                {
                    item.TotalBytes = response.Content.Headers.ContentLength;
                }

                var partial = item.TargetPath + ".part";
                await using (var target = File.Create(partial))
                await using (var source = await response.Content.ReadAsStreamAsync(cancellation.Token).ConfigureAwait(false))
                {
                    var buffer = new byte[81920];
                    int read;
                    while ((read = await source.ReadAsync(buffer, cancellation.Token).ConfigureAwait(false)) > 0)
                    {
                        await target.WriteAsync(buffer.AsMemory(0, read), cancellation.Token).ConfigureAwait(false);
                        lock (_gate)
                        {
                            item.BytesReceived += read;
                        }

                        Changed?.Invoke();
                    }
                }

                File.Move(partial, item.TargetPath, overwrite: true);
                lock (_gate)
                {
                    item.State = DownloadState.Done;
                    item.FinishedAt = DateTimeOffset.UtcNow;
                }
            }
            catch (OperationCanceledException)
            {
                RemovePartial(item);
                lock (_gate)
                {
                    item.State = DownloadState.Cancelled;
                    item.FinishedAt = DateTimeOffset.UtcNow;
                }
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException)
            {
                RemovePartial(item);
                lock (_gate)
                {
                    item.State = DownloadState.Failed;
                    item.Error = ex.Message;
                    item.FinishedAt = DateTimeOffset.UtcNow;
                }
            }
            finally
            {
                lock (_gate)
                {
                    _cancellations.Remove(item.Id);
                }

                Changed?.Invoke();
            }
        }
    }

    private static void RemovePartial(DownloadItem item)
    {
        try
        {
            var partial = item.TargetPath + ".part";
            if (File.Exists(partial))
            {
                File.Delete(partial);
            }
        }
        catch (IOException)
        {
            // A leftover .part file is not worth failing the download over.
        }
    }

    public void Dispose()
    {
        _disposed = true;
        _signal.Release();
        try
        {
            _worker.Wait(TimeSpan.FromSeconds(2));
        }
        catch (AggregateException)
        {
            // Shutting down; nothing useful left to do.
        }

        _http.Dispose();
        _signal.Dispose();
    }
}
