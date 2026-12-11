namespace ZamanGames.Application.Emulation.Input;

/// <summary>Device types a core can ask a frontend about, from the libretro device enum.</summary>
public static class RetroDevice
{
    public const uint None = 0;
    public const uint Joypad = 1;
    public const uint Analog = 5;
}

/// <summary>
/// The button ids a joypad reports, from the libretro joypad id enum. They are numbers, not
/// letters on a physical pad: a core asks for id 8 and means "the pad's A button", whatever key
/// the player bound to it.
/// </summary>
public static class RetroJoypadId
{
    public const uint B = 0;
    public const uint Y = 1;
    public const uint Select = 2;
    public const uint Start = 3;
    public const uint Up = 4;
    public const uint Down = 5;
    public const uint Left = 6;
    public const uint Right = 7;
    public const uint A = 8;
    public const uint X = 9;
    public const uint L = 10;
    public const uint R = 11;
    public const uint L2 = 12;
    public const uint R2 = 13;
    public const uint L3 = 14;
    public const uint R3 = 15;

    /// <summary>
    /// RETRO_DEVICE_ID_JOYPAD_MASK. A core that was told the frontend supports bitmask input asks
    /// for this id once per frame instead of sixteen times, and gets every button in one value.
    /// </summary>
    public const uint Mask = 256;

    /// <summary>How many joypad bits a 16-bit pad mask can carry.</summary>
    public const int ButtonCount = 16;

    /// <summary>The ids in libretro order, for listing a mapping without magic numbers.</summary>
    public static IReadOnlyList<uint> All { get; } = Enumerable.Range(0, ButtonCount).Select(i => (uint)i).ToArray();
}

/// <summary>
/// One controller's buttons at one instant, as the 16-bit mask libretro defines. It is a value
/// type on purpose: a snapshot taken on the UI thread can be read on the emulation thread without
/// a lock, so a key press can never tear while a core is polling it.
/// </summary>
public readonly record struct RetroPadState(ushort Bits)
{
    /// <summary>Nothing pressed.</summary>
    public static RetroPadState Empty => new(0);

    /// <summary>Whether one libretro joypad id is pressed; an id outside the 16 bits is not.</summary>
    public bool IsPressed(uint id) => id < RetroJoypadId.ButtonCount && (Bits & (1 << (int)id)) != 0;

    /// <summary>The same state with one button held down.</summary>
    public RetroPadState With(uint id) =>
        id < RetroJoypadId.ButtonCount ? new RetroPadState((ushort)(Bits | (1 << (int)id))) : this;

    /// <summary>The same state with one button released.</summary>
    public RetroPadState Without(uint id) =>
        id < RetroJoypadId.ButtonCount ? new RetroPadState((ushort)(Bits & ~(1 << (int)id))) : this;

    /// <summary>How many buttons are held, for a test that wants to say "nothing is stuck".</summary>
    public int Count => System.Numerics.BitOperations.PopCount(Bits);

    /// <summary>The held ids in libretro order.</summary>
    public IEnumerable<uint> Pressed
    {
        get
        {
            for (var id = 0u; id < RetroJoypadId.ButtonCount; id++)
            {
                if (IsPressed(id))
                {
                    yield return id;
                }
            }
        }
    }
}

/// <summary>
/// The short Latin name of a joypad id, for a screen that lists what is held. These are the names
/// libretro itself uses, so a mapping screen and a core's input descriptors agree.
/// </summary>
public static class RetroPadNames
{
    private static readonly string[] Names =
    {
        "B", "Y", "Select", "Start", "Up", "Down", "Left", "Right",
        "A", "X", "L", "R", "L2", "R2", "L3", "R3",
    };

    /// <summary>The name of one button, or "?" for an id outside the sixteen.</summary>
    public static string Of(uint id) =>
        id < RetroJoypadId.ButtonCount ? Names[id] : "?";

    /// <summary>Names of the held buttons, joined for one line.</summary>
    public static string Describe(RetroPadState state) =>
        string.Join(" + ", state.Pressed.Select(Of));
}
