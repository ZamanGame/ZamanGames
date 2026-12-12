namespace ZamanGames.Application.Input;

/// <summary>
/// One pad, as the rest of the program sees it. The real device source and the test source implement
/// the same interface, so everything built on top - capture, bindings, the self check - is exercised
/// without a device attached.
/// </summary>
public interface IPadSource
{
    /// <summary>What this source is: xinput, directinput, a test feed, or a recorded stream.</summary>
    string Api { get; }

    /// <summary>The device name as the source reports it.</summary>
    string DeviceName { get; }

    /// <summary>True while the source has a device it can read.</summary>
    bool IsConnected { get; }

    /// <summary>The buttons held right now. Empty when nothing is pressed or nothing is connected.</summary>
    IReadOnlySet<uint> PressedButtons { get; }

    /// <summary>Raised once per button that goes down, so a capture can listen instead of polling.</summary>
    event Action<uint>? ButtonPressed;
}

/// <summary>
/// A pad fed from code. It is what makes the input layer testable: a test presses a button, the same
/// code path that a real pad would drive runs, and the result is checked without any hardware.
/// </summary>
public sealed class FakePadSource : IPadSource
{
    private readonly HashSet<uint> _pressed = new();

    public FakePadSource(string api = "test", string deviceName = "test pad") 
    {
        Api = api;
        DeviceName = deviceName;
    }

    public string Api { get; }

    public string DeviceName { get; }

    public bool IsConnected { get; private set; } = true;

    public IReadOnlySet<uint> PressedButtons => _pressed;

    public event Action<uint>? ButtonPressed;

    public void Disconnect() => IsConnected = false;

    public void Connect() => IsConnected = true;

    public void Press(uint button)
    {
        if (!IsConnected)
        {
            return;
        }

        if (_pressed.Add(button))
        {
            ButtonPressed?.Invoke(button);
        }
    }

    public void Release(uint button) => _pressed.Remove(button);

    public void ReleaseAll() => _pressed.Clear();
}

/// <summary>What a self check found on the pad in front of the user, in one line they can send.</summary>
public sealed record PadSelfCheck(string Api, string DeviceName, bool Connected, int ButtonsSeen, IReadOnlyList<uint> Pressed);

public static class PadSelfCheckReport
{
    /// <summary>
    /// One line, short enough to be read over a phone: what the pad said it was, and which buttons
    /// arrived. It reports what it saw and nothing it did not.
    /// </summary>
    public static string Format(PadSelfCheck check)
    {
        ArgumentNullException.ThrowIfNull(check);

        var seen = check.ButtonsSeen == 0
            ? "no buttons yet"
            : $"{check.ButtonsSeen} buttons";

        var pressed = check.Pressed.Count == 0
            ? "none pressed"
            : string.Join(",", check.Pressed.OrderBy(id => id));

        return $"pad: api={check.Api} device=\"{check.DeviceName}\" connected={(check.Connected ? "yes" : "no")} " +
               $"seen={seen} pressed=[{pressed}]";
    }
}
