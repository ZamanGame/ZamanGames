using ZamanGames.Application.Input;

namespace ZamanGames.Application.Emulation.Input;

/// <summary>
/// A real pad as the core sees it. The pad reports libretro ids already, so a press arrives as the
/// same number the core asks about - no second translation that could drift from the first.
/// </summary>
public sealed class PadInputSource : IInputSource
{
    private readonly IPadSource _pad;

    public PadInputSource(IPadSource pad)
    {
        _pad = pad ?? throw new ArgumentNullException(nameof(pad));
        PortCount = 1;
    }

    public int PortCount { get; }

    /// <summary>The pad behind this source, so a screen can say what it is reading.</summary>
    public IPadSource Pad => _pad;

    public RetroPadState Poll(int port)
    {
        if (port != 0 || !_pad.IsConnected)
        {
            return RetroPadState.Empty;
        }

        var bits = 0;
        foreach (var button in _pad.PressedButtons)
        {
            if (button < RetroJoypadId.ButtonCount)
            {
                bits |= 1 << (int)button;
            }
        }

        return new RetroPadState((ushort)bits);
    }
}

/// <summary>
/// Several sources answering as one. A player can use the keyboard and a pad in the same session, so
/// the states are combined rather than one replacing the other; a button held on either is held.
/// </summary>
public sealed class CombinedInputSource : IInputSource
{
    private readonly IInputSource[] _sources;

    public CombinedInputSource(params IInputSource[] sources)
    {
        _sources = sources?.Where(source => source is not null).ToArray() ?? Array.Empty<IInputSource>();
        PortCount = _sources.Length == 0 ? 1 : _sources.Max(source => source.PortCount);
    }

    public int PortCount { get; }

    public RetroPadState Poll(int port)
    {
        ushort bits = 0;
        foreach (var source in _sources)
        {
            bits |= source.Poll(port).Bits;
        }

        return new RetroPadState(bits);
    }
}
