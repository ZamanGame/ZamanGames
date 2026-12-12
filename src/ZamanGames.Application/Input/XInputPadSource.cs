using System.Runtime.InteropServices;

namespace ZamanGames.Application.Input;

/// <summary>
/// The pad Windows reports through XInput, as a source the rest of the program can read. The bit
/// mapping is XInput's own; the ids it produces are the libretro pad ids every core agrees on, so a
/// binding made here is the button a core receives.
/// </summary>
public sealed class XInputPadSource : IPadSource, IDisposable
{
    private const uint ErrorSuccess = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputGamepad
    {
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftThumbX;
        public short LeftThumbY;
        public short RightThumbX;
        public short RightThumbY;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct XInputState
    {
        public uint PacketNumber;
        public XInputGamepad Gamepad;
    }

    [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
    private static extern uint XInputGetState(uint userIndex, out XInputState state);

    private readonly uint _userIndex;
    private readonly Timer _timer;
    private readonly HashSet<uint> _pressed = new();
    private readonly object _gate = new();
    private bool _disposed;

    public XInputPadSource(uint userIndex = 0)
    {
        _userIndex = userIndex;
        _timer = new Timer(_ => Poll(), null, TimeSpan.Zero, TimeSpan.FromMilliseconds(16));
    }

    public string Api => "xinput";

    public string DeviceName { get; private set; } = "XInput pad";

    public bool IsConnected { get; private set; }

    public IReadOnlySet<uint> PressedButtons
    {
        get
        {
            lock (_gate)
            {
                return new HashSet<uint>(_pressed);
            }
        }
    }

    public event Action<uint>? ButtonPressed;

    /// <summary>XInput's button bits, each paired with the libretro id the cores expect.</summary>
    private static readonly (ushort Mask, uint Libretro)[] Map =
    {
        (0x0001, 4),  // dpad up
        (0x0002, 5),  // dpad down
        (0x0004, 6),  // dpad left
        (0x0008, 7),  // dpad right
        (0x0010, 3),  // start
        (0x0020, 2),  // back -> select
        (0x0040, 14), // left thumb -> L3
        (0x0080, 15), // right thumb -> R3
        (0x0100, 10), // left shoulder -> L
        (0x0200, 11), // right shoulder -> R
        (0x1000, 8),  // A
        (0x2000, 0),  // B
        (0x4000, 9),  // X
        (0x8000, 1),  // Y
    };

    private void Poll()
    {
        if (_disposed)
        {
            return;
        }

        uint result;
        XInputState state;
        try
        {
            result = XInputGetState(_userIndex, out state);
        }
        catch (DllNotFoundException)
        {
            // No XInput on this machine: the source stays disconnected and says so.
            IsConnected = false;
            return;
        }
        catch (EntryPointNotFoundException)
        {
            IsConnected = false;
            return;
        }

        IsConnected = result == ErrorSuccess;
        if (!IsConnected)
        {
            lock (_gate)
            {
                _pressed.Clear();
            }

            return;
        }

        DeviceName = $"XInput pad {_userIndex}";

        var now = new List<uint>();
        foreach (var (mask, libretro) in Map)
        {
            if ((state.Gamepad.Buttons & mask) != 0)
            {
                now.Add(libretro);
            }
        }

        List<uint> newlyPressed;
        lock (_gate)
        {
            newlyPressed = now.Where(button => !_pressed.Contains(button)).ToList();
            _pressed.Clear();
            foreach (var button in now)
            {
                _pressed.Add(button);
            }
        }

        foreach (var button in newlyPressed)
        {
            ButtonPressed?.Invoke(button);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _timer.Dispose();
    }
}
