namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// Sits between a core's two input callbacks and an <see cref="IInputSource"/>. The core calls the
/// poll callback once per frame and then asks about individual buttons; the poll takes the snapshot
/// the answers come from, so every question in one frame sees the same state.
/// </summary>
public sealed class LibretroInputRouter
{
    private readonly IInputSource _source;
    private readonly RetroPadState[] _snapshot;

    public LibretroInputRouter(IInputSource? source = null, int portCount = 2)
    {
        _source = source ?? NullInputSource.Instance;
        PortCount = Math.Clamp(portCount, 1, 8);
        _snapshot = new RetroPadState[PortCount];
    }

    /// <summary>How many ports are answered; a higher port number gets nothing pressed.</summary>
    public int PortCount { get; }

    /// <summary>Polls taken so far, so a run can prove the core asked rather than assumed.</summary>
    public long Polls { get; private set; }

    /// <summary>The snapshot the current frame's answers come from.</summary>
    public RetroPadState Current(int port) =>
        port >= 0 && port < PortCount ? _snapshot[port] : RetroPadState.Empty;

    /// <summary>Takes the snapshot. Called by the core's poll callback, never by the UI.</summary>
    public void Poll()
    {
        Polls++;
        for (var port = 0; port < PortCount; port++)
        {
            _snapshot[port] = _source.Poll(port);
        }
    }

    /// <summary>
    /// The answer to one question from the core. A joypad asks for a button id, or for the whole
    /// mask; an analog device asks for an axis and gets zero, because the keyboard is not a stick
    /// and pretending a half-pressed direction would be a lie the game acts on.
    /// </summary>
    public short State(uint port, uint device, uint index, uint id)
    {
        if (port >= (uint)PortCount)
        {
            return 0;
        }

        var state = _snapshot[port];

        switch (device)
        {
            case RetroDevice.Joypad:
                if (id == RetroJoypadId.Mask)
                {
                    return unchecked((short)state.Bits);
                }

                return state.IsPressed(id) ? (short)1 : (short)0;

            case RetroDevice.Analog:
                return 0;

            default:
                return 0;
        }
    }
}
