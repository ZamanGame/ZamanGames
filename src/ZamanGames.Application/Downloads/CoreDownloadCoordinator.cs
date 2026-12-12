using System.Collections.Concurrent;

namespace ZamanGames.Application.Downloads;

/// <summary>What happened to a core the user asked to download.</summary>
public sealed record CoreDownloadEvent(string CoreSlug, DownloadState State, string? CorePath, string? Detail);

/// <summary>
/// Ties a core to its download: asks the queue for the archive, and when that archive finishes it
/// unpacks it into the cores folder. Nothing installs silently - every end state is reported, so the
/// downloads screen can say what happened instead of leaving a finished bar with no core behind it.
/// </summary>
public sealed class CoreDownloadCoordinator : IDisposable
{
    private readonly DownloadQueue _queue;
    private readonly CoreDownloadService _service;
    private readonly ConcurrentDictionary<Guid, string> _pending = new();
    private bool _disposed;

    public CoreDownloadCoordinator(DownloadQueue queue, CoreDownloadService service)
    {
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _service = service ?? throw new ArgumentNullException(nameof(service));
        _queue.Changed += OnQueueChanged;
    }

    /// <summary>Raised when a core download ends, whatever the end was.</summary>
    public event Action<CoreDownloadEvent>? Finished;

    /// <summary>The queue behind this coordinator, so a screen can show it.</summary>
    public DownloadQueue Queue => _queue;

    public DownloadItem Enqueue(string coreSlug)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(coreSlug);
        var item = _service.EnqueueCore(coreSlug);
        _pending[item.Id] = coreSlug;
        return item;
    }

    private void OnQueueChanged()
    {
        foreach (var item in _queue.Items)
        {
            if (!_pending.TryGetValue(item.Id, out var slug))
            {
                continue;
            }

            switch (item.State)
            {
                case DownloadState.Done:
                    if (_pending.TryRemove(item.Id, out var finishedSlug))
                    {
                        var outcome = _service.Install(item);
                        Finished?.Invoke(new CoreDownloadEvent(
                            finishedSlug,
                            outcome.Result == CoreInstallResult.Installed ? DownloadState.Done : DownloadState.Failed,
                            outcome.CorePath,
                            outcome.Result == CoreInstallResult.Installed ? null : outcome.Result.ToString()));
                    }

                    break;

                case DownloadState.Failed:
                case DownloadState.Cancelled:
                    if (_pending.TryRemove(item.Id, out var endedSlug))
                    {
                        Finished?.Invoke(new CoreDownloadEvent(endedSlug, item.State, null, item.Error));
                    }

                    break;
            }
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _queue.Changed -= OnQueueChanged;
    }
}
