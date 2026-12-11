namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// The keyboard as a controller. The window reports key down and key up on the UI thread; a core
/// polls on the emulation thread. The state lives behind a lock that is held for a few instructions
/// on both sides, so the poll never waits on the UI and the UI never waits on a frame.
/// </summary>
public sealed class KeyboardInputSource : IInputSource
{
    private readonly RetroPadKeyMap _map;
    private readonly object _gate = new();
    private readonly ushort[] _ports;

    public KeyboardInputSource(RetroPadKeyMap? map = null, int portCount = 1)
    {
        _map = map ?? RetroPadKeyMap.CreateDefault();
        PortCount = Math.Max(1, portCount);
        _ports = new ushort[PortCount];
    }

    public int PortCount { get; }

    /// <summary>The mapping this source applies, so a screen can show it.</summary>
    public RetroPadKeyMap Map => _map;

    /// <summary>Holds the button bound to a key. A key with no binding changes nothing.</summary>
    public bool Press(string? keyName, int port = 0)
    {
        if (!_map.TryMap(keyName, out var id) || port < 0 || port >= PortCount)
        {
            return false;
        }

        lock (_gate)
        {
            _ports[port] = (ushort)(_ports[port] | (1 << (int)id));
        }

        return true;
    }

    /// <summary>Releases the button bound to a key.</summary>
    public bool Release(string? keyName, int port = 0)
    {
        if (!_map.TryMap(keyName, out var id) || port < 0 || port >= PortCount)
        {
            return false;
        }

        lock (_gate)
        {
            _ports[port] = (ushort)(_ports[port] & ~(1 << (int)id));
        }

        return true;
    }

    /// <summary>
    /// Releases everything on every port. The window calls this when it loses focus: a key-up that
    /// arrives at another window would otherwise leave a button held forever and the game walking
    /// into a wall on its own.
    /// </summary>
    public void ReleaseAll()
    {
        lock (_gate)
        {
            Array.Clear(_ports);
        }
    }

    public RetroPadState Poll(int port)
    {
        if (port < 0 || port >= PortCount)
        {
            return RetroPadState.Empty;
        }

        lock (_gate)
        {
            return new RetroPadState(_ports[port]);
        }
    }
}
