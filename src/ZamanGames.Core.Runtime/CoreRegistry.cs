using ZamanGames.Core.Contracts;

namespace ZamanGames.Core.Runtime;

/// <summary>In-memory registry of installed cores. Selection is by system id, never by UI order.</summary>
public sealed class CoreRegistry : ICoreRegistry
{
    private readonly Dictionary<string, ICoreAdapter> _adapters = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyCollection<CoreDescriptor> Cores =>
        _adapters.Values.Select(a => a.Descriptor).ToArray();

    public void Register(ICoreAdapter adapter)
    {
        ArgumentNullException.ThrowIfNull(adapter);
        if (string.IsNullOrWhiteSpace(adapter.Descriptor.CoreId))
        {
            throw new ArgumentException("A core must have a non-empty CoreId.", nameof(adapter));
        }

        _adapters[adapter.Descriptor.CoreId] = adapter;
    }

    public bool Unregister(string coreId) => _adapters.Remove(coreId);

    public IReadOnlyList<ICoreAdapter> FindForSystem(string systemId) =>
        _adapters.Values
            .Where(a => a.Descriptor.SystemIds.Contains(systemId, StringComparer.OrdinalIgnoreCase))
            .OrderBy(a => a.Descriptor.Kind == CoreIntegrationKind.TestAdapter ? 1 : 0)
            .ThenBy(a => a.Descriptor.CoreId, StringComparer.Ordinal)
            .ToArray();
}
