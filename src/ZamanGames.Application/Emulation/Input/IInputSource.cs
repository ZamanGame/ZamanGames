namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// Where a running core gets its buttons from. The core polls once per frame, so an implementation
/// must answer with the current state and never block the emulation thread.
/// </summary>
public interface IInputSource
{
    /// <summary>How many controller ports this source can fill.</summary>
    int PortCount { get; }

    /// <summary>The buttons held on a port right now. An unknown port is nothing pressed.</summary>
    RetroPadState Poll(int port);
}

/// <summary>A source that never reports a press: what a headless run and a broken device get.</summary>
public sealed class NullInputSource : IInputSource
{
    public static NullInputSource Instance { get; } = new();

    public int PortCount => 1;

    public RetroPadState Poll(int port) => RetroPadState.Empty;
}

/// <summary>
/// A source that hands out prepared states, one per poll. It exists so a test and the diagnostics
/// screen can drive the exact callback a core would call, without a keyboard and without a game.
/// </summary>
public sealed class ScriptedInputSource : IInputSource
{
    private readonly IReadOnlyList<RetroPadState> _frames;
    private int _index;

    public ScriptedInputSource(IReadOnlyList<RetroPadState> frames, int portCount = 1)
    {
        _frames = frames ?? throw new ArgumentNullException(nameof(frames));
        PortCount = Math.Max(1, portCount);
    }

    public int PortCount { get; }

    /// <summary>How many times a core has polled this source.</summary>
    public int Polls { get; private set; }

    /// <summary>
    /// The next prepared state, and after the list runs out the last one repeats: a stuck last
    /// frame is easier to spot in a test than a source that silently starts reporting nothing.
    /// </summary>
    public RetroPadState Poll(int port)
    {
        Polls++;
        if (_frames.Count == 0)
        {
            return RetroPadState.Empty;
        }

        var frame = _frames[Math.Min(_index, _frames.Count - 1)];
        _index++;
        return frame;
    }
}
