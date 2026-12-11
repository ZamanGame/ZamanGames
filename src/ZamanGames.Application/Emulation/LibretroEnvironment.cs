using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation;

/// <summary>The pixel formats a libretro core can ask a frontend to accept.</summary>
public enum LibretroPixelFormat : uint
{
    /// <summary>0RGB1555, 16 bits per pixel, the libretro default.</summary>
    Rgb1555 = 0,

    /// <summary>XRGB8888, 32 bits per pixel.</summary>
    Xrgb8888 = 1,

    /// <summary>RGB565, 16 bits per pixel.</summary>
    Rgb565 = 2,
}

/// <summary>
/// Answers the environment calls a core makes. It is deliberately explicit: every command either
/// has a real answer or is declined, and the declined ones are recorded, so "the core asked for
/// something we do not support" is a fact the app can show instead of a silent false.
/// </summary>
public sealed class LibretroEnvironment
{
    public const uint SetPixelFormat = 10;
    public const uint GetSystemDirectory = 9;
    public const uint GetSaveDirectory = 31;
    public const uint GetCanDupe = 3;
    public const uint SetInputDescriptors = 11;
    public const uint GetLogInterface = 27;
    public const uint Shutdown = 7;
    public const uint GetLanguage = 39;
    public const uint GetInputBitmasks = 51;
    public const uint GetVariable = 15;
    public const uint SetVariables = 16;
    public const uint GetCoreOptionsVersion = 52;
    public const uint GetVariableUpdate = 17;

    /// <summary>RETRO_LANGUAGE_ARABIC in the libretro language enum.</summary>
    private const uint LanguageArabic = 11;

    private readonly Dictionary<string, string> _variables = new(StringComparer.OrdinalIgnoreCase);
    // A set, not a list: a real core asks the same question every frame, and a screen that lists
    // one declined command a thousand times tells the user nothing.
    private readonly SortedSet<uint> _declined = new();

    public LibretroEnvironment(string systemDirectory, string saveDirectory, string language)
    {
        SystemDirectory = systemDirectory;
        SaveDirectory = saveDirectory;
        Language = language;
    }

    public string SystemDirectory { get; }

    public string SaveDirectory { get; }

    /// <summary>"ar" or "en"; the core is told Arabic or English and nothing else.</summary>
    public string Language { get; }

    /// <summary>The format the core asked for and we accepted; 0RGB1555 until a core asks.</summary>
    public LibretroPixelFormat PixelFormat { get; private set; } = LibretroPixelFormat.Rgb1555;

    /// <summary>Commands the core asked for that this frontend does not implement yet.</summary>
    public IReadOnlyCollection<uint> DeclinedCommands => _declined;

    public bool ShutdownRequested { get; private set; }

    /// <summary>Sets a core option value the core can read back through GET_VARIABLE.</summary>
    public void SetVariable(string key, string value) => _variables[key] = value;

    public bool Handle(uint command, IntPtr data)
    {
        switch (command)
        {
            case GetSystemDirectory:
                WriteString(data, SystemDirectory);
                return true;

            case GetSaveDirectory:
                WriteString(data, SaveDirectory);
                return true;

            case GetCanDupe:
                Marshal.WriteByte(data, 1);
                return true;

            case SetPixelFormat:
                if (data == IntPtr.Zero)
                {
                    return false;
                }

                var requested = (LibretroPixelFormat)Marshal.ReadInt32(data);
                if (!Enum.IsDefined(requested))
                {
                    return false;
                }

                PixelFormat = requested;
                return true;

            case SetInputDescriptors:
                // Descriptors are accepted: the frontend may not draw them yet, but ignoring them
                // is not the same as refusing, and refusing makes some cores give up on input.
                return true;

            case GetLanguage:
                Marshal.WriteInt32(data, Language == "ar" ? (int)LanguageArabic : 0);
                return true;

            case GetCoreOptionsVersion:
                Marshal.WriteInt32(data, 1);
                return true;

            case GetVariableUpdate:
                // False means "no option changed since the last frame", which is the truth here and
                // the answer a core expects; it is not a gap in the frontend.
                return false;

            case GetVariable:
                return TryReadVariable(data);

            case SetVariables:
                return TryReadVariables(data);

            case Shutdown:
                ShutdownRequested = true;
                return true;

            case GetInputBitmasks:
                // The input router answers RETRO_DEVICE_ID_JOYPAD_MASK, so a core may ask once per
                // frame for all sixteen buttons instead of sixteen times.
                return true;

            case GetLogInterface:
            default:
                _declined.Add(command);
                return false;
        }
    }

    private bool TryReadVariable(IntPtr data)
    {
        if (data == IntPtr.Zero)
        {
            return false;
        }

        var key = Marshal.PtrToStringUTF8(Marshal.ReadIntPtr(data));
        if (string.IsNullOrEmpty(key) || !_variables.TryGetValue(key, out var value))
        {
            return false;
        }

        var pointer = Marshal.StringToCoTaskMemUTF8(value);
        Marshal.WriteIntPtr(data, pointer);
        return true;
    }

    private bool TryReadVariables(IntPtr data)
    {
        if (data == IntPtr.Zero)
        {
            return false;
        }

        // The core hands us an array of retro_variable { key, value } terminated by a null key,
        // each carrying its own default. The first value of each list is the core's default.
        var cursor = data;
        while (true)
        {
            var keyPointer = Marshal.ReadIntPtr(cursor);
            if (keyPointer == IntPtr.Zero)
            {
                break;
            }

            var valuePointer = Marshal.ReadIntPtr(cursor, IntPtr.Size);
            var key = Marshal.PtrToStringUTF8(keyPointer);
            var value = Marshal.PtrToStringUTF8(valuePointer);

            if (!string.IsNullOrEmpty(key) && !_variables.ContainsKey(key))
            {
                var firstOption = value?.Split('|', StringSplitOptions.TrimEntries).FirstOrDefault();
                if (!string.IsNullOrEmpty(firstOption))
                {
                    _variables[key] = firstOption;
                }
            }

            cursor += IntPtr.Size * 2;
        }

        return true;
    }

    private static void WriteString(IntPtr data, string value)
    {
        if (data == IntPtr.Zero)
        {
            return;
        }

        Marshal.WriteIntPtr(data, Marshal.StringToCoTaskMemUTF8(value));
    }
}
