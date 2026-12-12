using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation.Hosting;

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
    public const uint SetControllerInfo = 35;
    public const uint SetContentInfoOverride = 65;
    public const uint SetCoreOptionsDisplay = 55;
    public const uint SetCoreOptionsUpdateDisplay = 69;
    public const uint GetDiskControlVersion = 57;
    public const uint SetHwRender = 14;
    public const uint GetPreferredHwRender = 56;

    /// <summary>RETRO_HW_CONTEXT_OPENGL in the libretro context enum.</summary>
    private const uint HardwareContextOpenGl = 2;

    /// <summary>RETRO_LANGUAGE_ARABIC in the libretro language enum.</summary>
    private const uint LanguageArabic = 11;

    // A core that crashes while the frontend answers it leaves no trace of which question it was
    // asking. Setting ZAMAN_TRACE_ENV=1 prints every environment command as it arrives, so a
    // support report says which one killed the core instead of "it crashed".
    private static readonly bool Trace = Environment.GetEnvironmentVariable("ZAMAN_TRACE_ENV") == "1";

    // retro_log_printf_t: (level, format, ...) - a C variadic function cannot be called from managed
    // code, so the callback prints the format string and stops there. That is enough to see which
    // step a core reached before it died.
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroLogDelegate(uint level, IntPtr format, IntPtr args);

    private static readonly RetroLogDelegate LogCallback = OnCoreLog;

    private static readonly IntPtr ManagedLogPointer = Marshal.GetFunctionPointerForDelegate(LogCallback);

    /// <summary>
    /// The callback handed to the core: the C shim when it is present, because only C can walk the
    /// variadic arguments a core logs with, and the managed one otherwise.
    /// </summary>
    private static readonly IntPtr LogPointer = CoreLogShim.Pointer ?? ManagedLogPointer;

    /// <summary>
    /// Where a core's own messages go when the frontend wants them somewhere other than the error
    /// stream: a core that refuses a game usually says why in its own words, and a window has no
    /// console to read.
    /// </summary>
    public static Action<uint, string>? CoreLog { get; set; }

    private static void OnCoreLog(uint level, IntPtr format, IntPtr args)
    {
        var text = FormatCoreLog(format, args);

        ForwardCoreLog(level, text);

        if (!Trace)
        {
            return;
        }

        Console.Error.WriteLine($"core log {level}: {text}");
        Console.Error.Flush();
    }

    /// <summary>Hands one finished core message to whoever is listening.</summary>
    internal static void ForwardCoreLog(uint level, string text)
    {
        var sink = CoreLog;
        if (sink is null)
        {
            return;
        }

        try
        {
            sink(level, text);
        }
        catch (Exception)
        {
            // A logging sink that throws must never take the core down with it.
        }
    }

    /// <summary>
    /// Renders a core's printf-style message. The callback is a C variadic function, so the arguments
    /// arrive as a va_list that only the C library can walk: the format string alone says "%s" and
    /// nothing about what the core wanted to say, which is the one thing worth having when a core
    /// refuses a game or dies.
    /// </summary>
    private static string FormatCoreLog(IntPtr format, IntPtr args)
    {
        if (format == IntPtr.Zero)
        {
            return "";
        }

        if (args == IntPtr.Zero)
        {
            return Marshal.PtrToStringUTF8(format) ?? "";
        }

        const int size = 2048;
        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            var written = OperatingSystem.IsWindows()
                ? WindowsVsnprintf(buffer, (UIntPtr)size, format, args)
                : UnixVsnprintf(buffer, (UIntPtr)size, format, args);

            var rendered = Marshal.PtrToStringUTF8(buffer) ?? "";
            return written <= 0 || rendered.Length == 0 ? Marshal.PtrToStringUTF8(format) ?? "" : rendered;
        }
        catch (DllNotFoundException)
        {
            return Marshal.PtrToStringUTF8(format) ?? "";
        }
        catch (EntryPointNotFoundException)
        {
            return Marshal.PtrToStringUTF8(format) ?? "";
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    [DllImport("ucrtbase.dll", EntryPoint = "vsnprintf", CallingConvention = CallingConvention.Cdecl)]
    private static extern int WindowsVsnprintf(IntPtr buffer, UIntPtr size, IntPtr format, IntPtr args);

    [DllImport("libc", EntryPoint = "vsnprintf", CallingConvention = CallingConvention.Cdecl)]
    private static extern int UnixVsnprintf(IntPtr buffer, UIntPtr size, IntPtr format, IntPtr args);

    private readonly Dictionary<string, string> _variables = new(StringComparer.OrdinalIgnoreCase);
    // A set, not a list: a real core asks the same question every frame, and a screen that lists
    // one declined command a thousand times tells the user nothing.
    // The core calls this callback on its own thread while the app reads the list to report what a
    // core asked for, so the set is guarded and every read gets a copy: enumerating the live set is
    // what threw "Collection was modified after the enumerator was instantiated" and killed a run.
    private readonly object _declinedLock = new();
    private readonly SortedSet<uint> _declined = new();

    /// <summary>
    /// The graphics context this frontend can give a core that draws through the driver. Null means
    /// none, and a core that needs one is told so instead of being handed a context that is not
    /// there.
    /// </summary>
    public GlContext? Graphics { get; set; }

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

    /// <summary>
    /// The file extensions the core says it takes, and whether it wants a path or the bytes. A core
    /// that answers this question is telling the frontend how to hand it a game; answering it is
    /// what keeps the core from having to guess.
    /// </summary>
    public IReadOnlyList<string> ContentExtensions { get; private set; } = Array.Empty<string>();

    /// <summary>Whether the core wants the file path instead of the loaded bytes.</summary>
    public bool NeedFullPath { get; private set; }

    /// <summary>Commands the core asked for that this frontend does not implement yet.</summary>
    public IReadOnlyCollection<uint> DeclinedCommands
    {
        get
        {
            lock (_declinedLock)
            {
                return _declined.ToArray();
            }
        }
    }

    public bool ShutdownRequested { get; private set; }

    /// <summary>Sets a core option value the core can read back through GET_VARIABLE.</summary>
    public void SetVariable(string key, string value) => _variables[key] = value;

    /// <summary>The last exception this callback swallowed, if any. An exception that crosses back
    /// into the core's own thread kills the process, so every command is answered instead.</summary>
    public string? LastError { get; private set; }

    public bool Handle(uint command, IntPtr data)
    {
        try
        {
            return HandleCore(command, data);
        }
        catch (Exception ex)
        {
            // A frontend that throws across the ABI takes the whole process down with it, and the
            // core cannot tell anyone why. The command is answered "no" instead, and the reason is
            // kept so the session can report it.
            LastError = $"{command}: {ex.GetType().Name}: {ex.Message}";
            return false;
        }
    }

    private bool HandleCore(uint command, IntPtr data)
    {
        if (Trace)
        {
            Console.Error.WriteLine($"env {command} data=0x{data.ToInt64():X}");
            Console.Error.Flush();
        }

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

            case SetControllerInfo:
                // Controllers are handled by the input router, so a core describing its controller
                // ports is not asking for something we cannot do.
                return true;

            case SetContentInfoOverride:
                return TryReadContentInfo(data);

            case SetInputDescriptors:
                // Descriptors are accepted: the frontend may not draw them yet, but ignoring them
                // is not the same as refusing, and refusing makes some cores give up on input.
                return true;

            case GetLanguage:
                Marshal.WriteInt32(data, Language == "ar" ? (int)LanguageArabic : 0);
                return true;

            case GetCoreOptionsVersion:
                // Version 1 means "this frontend understands SET_CORE_OPTIONS". A core that is told
                // zero falls back to the older SET_VARIABLES path, and Snes9x segfaults when it
                // does, so the answer stays at 1 and a core-option list we cannot store is
                // declined explicitly instead.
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
                // frame for all sixteen buttons instead of sixteen times. The answer is a value,
                // not only a yes: a core reads the byte, so it has to be written.
                if (data != IntPtr.Zero)
                {
                    Marshal.WriteByte(data, 1);
                }

                return true;

            case SetCoreOptionsDisplay:
            case SetCoreOptionsUpdateDisplay:
                // The frontend is told to show or hide an option in a menu we do not draw yet.
                // Accepting costs nothing and refusing makes some cores treat the option list as
                // broken.
                return true;

            case GetDiskControlVersion:
                // The core asks which disk-control interface version this frontend speaks. Saying
                // "none" is the truth, but the answer still has to be written: a core that gets a
                // refusal and then reads the number it passed in reads its own stack.
                if (data != IntPtr.Zero)
                {
                    Marshal.WriteInt32(data, 0);
                }

                return true;

            case GetPreferredHwRender:
                if (Graphics is null)
                {
                    return false;
                }

                Marshal.WriteInt32(data, (int)HardwareContextOpenGl);
                return true;

            case SetHwRender:
                return AcceptHardwareRender(data);

            case GetLogInterface:
                // A core that can log tells us where it stopped. The callback is one function
                // pointer, and it writes to our own error stream only while tracing, so a normal
                // session stays quiet.
                if (data == IntPtr.Zero)
                {
                    return false;
                }

                Marshal.WriteIntPtr(data, LogPointer);
                return true;

            default:
                lock (_declinedLock)
                {
                    _declined.Add(command);
                }

                return false;
        }
    }

    /// <summary>
    /// Fills the two callbacks the frontend owns in struct retro_hw_render_callback: which
    /// framebuffer to draw into, and where a GL function lives. The core fills context_reset and
    /// keeps it; everything else stays as the core set it.
    /// </summary>
    private bool AcceptHardwareRender(IntPtr data)
    {
        if (Graphics is null || data == IntPtr.Zero || IntPtr.Size != 8)
        {
            return false;
        }

        _sharedGraphics = Graphics;
        Marshal.WriteIntPtr(data, 16, Marshal.GetFunctionPointerForDelegate(CurrentFramebufferCallback));
        Marshal.WriteIntPtr(data, 24, Marshal.GetFunctionPointerForDelegate(ProcAddressCallback));

        // The core fills context_reset and expects the frontend to call it once the context is
        // current: that is where it builds its GL objects. A core whose reset never runs draws with
        // state that was never created.
        var reset = Marshal.ReadIntPtr(data, 8);
        if (reset != IntPtr.Zero)
        {
            var callback = Marshal.GetDelegateForFunctionPointer<ContextResetDelegate>(reset);
            callback();
        }

        return true;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ContextResetDelegate();

    private static readonly GetCurrentFramebufferDelegate CurrentFramebufferCallback = OnGetCurrentFramebuffer;

    private static readonly GetProcAddressDelegate ProcAddressCallback = OnGetProcAddress;

    // The core asks for GL entry points through a plain function pointer with no context argument,
    // so the context has to be reachable from a static. One core runs per process, so one slot.
    private static GlContext? _sharedGraphics;

    /// <summary>
    /// The framebuffer a hardware-rendered core draws into: one this frontend made at the size the
    /// core reports, so the rectangle read back is the rectangle drawn. Zero means no framebuffer
    /// has been made yet, which is the context's default - the first frame lands there.
    /// </summary>
    private static UIntPtr OnGetCurrentFramebuffer() =>
        _sharedGraphics is null ? UIntPtr.Zero : _sharedGraphics.CurrentFramebuffer;

    private static IntPtr OnGetProcAddress(IntPtr name)
    {
        if (_sharedGraphics is null || name == IntPtr.Zero)
        {
            return IntPtr.Zero;
        }

        var text = Marshal.PtrToStringUTF8(name);
        return string.IsNullOrEmpty(text) ? IntPtr.Zero : _sharedGraphics.GetProcAddress(text);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate UIntPtr GetCurrentFramebufferDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GetProcAddressDelegate(IntPtr name);

    /// <summary>
    /// Reads struct retro_system_content_info_override: the extensions the core takes, then two
    /// flags. Cores disagree about the first field. libretro.h declares it as an array of strings
    /// ending in null, and Mesen's build sends one pipe-separated string instead; reading Mesen's
    /// string as an array of pointers is a crash, so the shape is detected before it is used. Both
    /// shapes are read, and anything that looks like neither is refused rather than dereferenced.
    /// </summary>
    private bool TryReadContentInfo(IntPtr data)
    {
        if (data == IntPtr.Zero || IntPtr.Size != 8)
        {
            return false;
        }

        var extensions = new List<string>();
        var first = Marshal.ReadIntPtr(data);
        if (first != IntPtr.Zero)
        {
            if (LooksLikeText(first))
            {
                var list = Marshal.PtrToStringUTF8(first);
                if (!string.IsNullOrWhiteSpace(list))
                {
                    extensions.AddRange(list.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
                }
            }
            else
            {
                // At most 32 entries, so a core that forgets the terminating null cannot walk us
                // through memory until we fault.
                var cursor = first;
                for (var index = 0; index < 32; index++)
                {
                    var textPointer = Marshal.ReadIntPtr(cursor);
                    if (textPointer == IntPtr.Zero)
                    {
                        break;
                    }

                    if (!IsTextPointer(textPointer))
                    {
                        return false;
                    }

                    var extension = Marshal.PtrToStringUTF8(textPointer);
                    if (!string.IsNullOrEmpty(extension))
                    {
                        extensions.Add(extension);
                    }

                    cursor += IntPtr.Size;
                }
            }
        }

        ContentExtensions = extensions;
        NeedFullPath = Marshal.ReadByte(data, IntPtr.Size) != 0;
        return true;
    }

    /// <summary>
    /// Whether a pointer leads to a string: it is a real address and its first byte is printable.
    /// Used for the entries of an extensions array, where each entry is a pointer to a name.
    /// </summary>
    private static bool IsTextPointer(IntPtr pointer)
    {
        if (pointer.ToInt64() < 0x10000)
        {
            return false;
        }

        var first = Marshal.ReadByte(pointer);
        return first >= 0x20 && first <= 0x7E;
    }

    /// <summary>
    /// Whether the eight bytes at a pointer are printable text rather than an address. A list of
    /// extensions sent as one string ("nes|fds|unf") is printable; an array of pointers is not.
    /// </summary>
    private static bool LooksLikeText(IntPtr pointer)
    {
        if (pointer.ToInt64() < 0x10000)
        {
            return false;
        }

        var value = Marshal.ReadIntPtr(pointer).ToInt64();
        if (value < 0x10000)
        {
            return false;
        }

        for (var offset = 0; offset < IntPtr.Size; offset++)
        {
            var b = Marshal.ReadByte(pointer, offset);
            if (b < 0x20 || b > 0x7E)
            {
                return false;
            }
        }

        return true;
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
            // A refused option still has to leave the out pointer null. A core that gets "no" and
            // then copies whatever was in the slot overflows its own stack buffer, which is what
            // Flycast did: "stack smashing detected" before it ever loaded a game.
            Marshal.WriteIntPtr(data, IntPtr.Size, IntPtr.Zero);
            return false;
        }

        // struct retro_variable { const char *key; const char *value; }: the answer goes in the
        // second field. Writing it over the key pointer left the core reading an uninitialised
        // stack slot as its option value, and Flycast copied that into a fixed buffer and smashed
        // its own stack.
        if (Trace)
        {
            Console.Error.WriteLine($"  variable {key} = {value}");
            Console.Error.Flush();
        }

        var pointer = Marshal.StringToCoTaskMemUTF8(value);
        Marshal.WriteIntPtr(data, IntPtr.Size, pointer);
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
