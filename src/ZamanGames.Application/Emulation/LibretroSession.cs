using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation.Hosting;
using ZamanGames.Application.Emulation.Input;

namespace ZamanGames.Application.Emulation;

/// <summary>What a core says about its own picture and sound timing.</summary>
public sealed record LibretroAvInfo(
    int BaseWidth,
    int BaseHeight,
    int MaxWidth,
    int MaxHeight,
    double Fps,
    double SampleRate)
{
    /// <summary>What a core that never answered leaves behind.</summary>
    public static LibretroAvInfo Unknown { get; } = new(0, 0, 0, 0, 0, 0);

    /// <summary>Whether the core answered with a usable rate and picture size.</summary>
    public bool IsUsable => SampleRate > 0 && Fps > 0 && BaseWidth > 0 && BaseHeight > 0;
}

/// <summary>What one headless run of a core produced.</summary>
public sealed record CoreRunResult(
    bool Loaded,
    int FramesRequested,
    int FramesDelivered,
    int AudioFrames,
    int LastFrameWidth,
    int LastFrameHeight,
    string? Error,
    int InputPolls = 0)
{
    /// <summary>Frames per second the core reports, or 0 when it never said.</summary>
    public double Fps { get; init; }

    /// <summary>The rate the core produces audio at, or 0 when it never said.</summary>
    public double SampleRate { get; init; }
}

/// <summary>
/// A headless libretro session: it hands a core the callbacks a frontend must provide, inits it,
/// loads a game, runs a number of frames and tears everything down. Video frames are converted by
/// the caller, sound goes to an <see cref="IAudioReceiver"/> and buttons come from an
/// <see cref="IInputSource"/>, so the whole pipeline can be driven without a window and every
/// count in <see cref="CoreRunResult"/> is something the core actually did.
/// </summary>
public sealed class LibretroSession : IDisposable
{
    // Every delegate must stay reachable for as long as the core can call it, otherwise the GC
    // collects the thunk and the next call from native code jumps into freed memory.
    private readonly RetroEnvironmentDelegate _environment;
    private readonly RetroVideoRefreshDelegate _videoRefresh;
    private readonly RetroAudioSampleDelegate _audioSample;
    private readonly RetroAudioSampleBatchDelegate _audioSampleBatch;
    private readonly RetroInputPollDelegate _inputPoll;
    private readonly RetroInputStateDelegate _inputState;

    private readonly LibretroEnvironment _environmentState;
    private readonly LibretroInputRouter _input;
    private readonly IAudioReceiver? _audio;
    private readonly IntPtr _handle;
    private readonly RetroInitDelegate _init;
    private readonly RetroDeinitDelegate _deinit;
    private readonly RetroLoadGameDelegate _loadGame;
    private readonly RetroUnloadGameDelegate _unloadGame;
    private readonly RetroRunDelegate _run;
    private readonly RetroGetSystemAvInfoDelegate _getAvInfo;
    private readonly RetroGetMemoryDataDelegate _getMemoryData;
    private readonly RetroGetMemorySizeDelegate _getMemorySize;
    private readonly RetroSerializeSizeDelegate _serializeSize;
    private readonly RetroSerializeDelegate _serialize;
    private readonly RetroUnserializeDelegate _unserialize;

    /// <summary>RETRO_MEMORY_SAVE_RAM: the battery save a game keeps in the cartridge.</summary>
    private const uint MemorySaveRam = 0;

    private bool _initialized;
    private bool _started;
    private bool _disposed;
    private int _framesDelivered;
    private long _audioFrames;
    private int _graphicsThread;

    private int _lastWidth;
    private int _lastHeight;

    /// <summary>Width of the last frame the core delivered, for diagnostics that look at it.</summary>
    public int LastWidth => _lastWidth;

    /// <summary>Height of the last frame the core delivered.</summary>
    public int LastHeight => _lastHeight;

    private LibretroSession(
        IntPtr handle,
        string directory,
        string language,
        IInputSource? input,
        IAudioReceiver? audio)
    {
        _handle = handle;
        SystemDirectory = directory;
        SaveDirectory = directory;

        _input = new LibretroInputRouter(input);
        _audio = audio;

        _environmentState = new LibretroEnvironment(directory, directory, language);

        // A core that draws through the driver needs a context from us. Without one the core is told
        // so and refuses the game, which the screen says in Arabic; with one it draws and we read
        // the frame back into the same buffer the software cores fill.
        Graphics = GlContext.TryCreate();
        _environmentState.Graphics = Graphics;
        _environment = (command, data) => _environmentState.Handle(command, data);
        _videoRefresh = OnVideoRefresh;
        _audioSample = OnAudioSample;
        _audioSampleBatch = OnAudioSampleBatch;
        _inputPoll = _input.Poll;
        _inputState = _input.State;

        _init = Load<RetroInitDelegate>("retro_init");
        _deinit = Load<RetroDeinitDelegate>("retro_deinit");
        _loadGame = Load<RetroLoadGameDelegate>("retro_load_game");
        _unloadGame = Load<RetroUnloadGameDelegate>("retro_unload_game");
        _run = Load<RetroRunDelegate>("retro_run");
        _getAvInfo = Load<RetroGetSystemAvInfoDelegate>("retro_get_system_av_info");
        _getMemoryData = Load<RetroGetMemoryDataDelegate>("retro_get_memory_data");
        _getMemorySize = Load<RetroGetMemorySizeDelegate>("retro_get_memory_size");
        _serializeSize = Load<RetroSerializeSizeDelegate>("retro_serialize_size");
        _serialize = Load<RetroSerializeDelegate>("retro_serialize");
        _unserialize = Load<RetroUnserializeDelegate>("retro_unserialize");

        Call<RetroSetEnvironmentDelegate>("retro_set_environment")(_environment);
        Call<RetroSetVideoRefreshDelegate>("retro_set_video_refresh")(_videoRefresh);
        Call<RetroSetAudioSampleDelegate>("retro_set_audio_sample")(_audioSample);
        Call<RetroSetAudioSampleBatchDelegate>("retro_set_audio_sample_batch")(_audioSampleBatch);
        Call<RetroSetInputPollDelegate>("retro_set_input_poll")(_inputPoll);
        Call<RetroSetInputStateDelegate>("retro_set_input_state")(_inputState);
    }

    /// <summary>The graphics context given to a hardware-rendered core, or null when there is none.</summary>
    public GlContext? Graphics { get; }

    public string SystemDirectory { get; }

    public string SaveDirectory { get; }

    /// <summary>The pixel format the core settled on, which a renderer must convert from.</summary>
    public LibretroPixelFormat PixelFormat => _environmentState.PixelFormat;

    /// <summary>
    /// Sets a core option before the core initialises. Options are the core's own switches; the
    /// frontend's job is to have an answer ready when the core asks, not to leave it guessing.
    /// </summary>
    public void SetCoreOption(string key, string value) => _environmentState.SetVariable(key, value);

    /// <summary>Environment commands the core asked for that are not implemented yet.</summary>
    public IReadOnlyCollection<uint> DeclinedCommands => _environmentState.DeclinedCommands;

    /// <summary>The last environment command this frontend failed to answer, when one threw.</summary>
    public string? EnvironmentError => _environmentState.LastError;

    /// <summary>Set by a core that asked the frontend to shut down.</summary>
    public bool ShutdownRequested => _environmentState.ShutdownRequested;

    /// <summary>The picture and sound timing the core reported after loading a game.</summary>
    public LibretroAvInfo AvInfo { get; private set; } = LibretroAvInfo.Unknown;

    /// <summary>How many times the core asked for input, which proves it reads the pad at all.</summary>
    public long InputPolls => _input.Polls;

    /// <summary>The last frame the core handed over, as raw bytes in the core's own pixel format.</summary>
    public byte[] LastFrame { get; private set; } = Array.Empty<byte>();

    /// <summary>
    /// Raised for every frame the core delivers, so a renderer can draw it. The frame is handed
    /// over with its own pitch and the negotiated pixel format; converting it is the renderer's job.
    /// </summary>
    public event Action<LibretroFrame>? FrameReady;

    public static LibretroSession Open(
        string corePath,
        string workingDirectory,
        string language = "ar",
        IInputSource? input = null,
        IAudioReceiver? audio = null)
    {
        var handle = NativeLibrary.Load(corePath);
        try
        {
            return new LibretroSession(handle, workingDirectory, language, input, audio);
        }
        catch
        {
            NativeLibrary.Free(handle);
            throw;
        }
    }

    /// <summary>
    /// Initialises the core and loads the game once. A core that refuses the game is reported,
    /// not run anyway, and the session stays unstarted.
    /// </summary>
    public CoreRunResult Start(string? gamePath)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        if (_started)
        {
            return new CoreRunResult(true, 0, 0, 0, 0, 0, null);
        }

        _init();
        _initialized = true;

        var gameInfoPointer = IntPtr.Zero;
        var pathPointer = IntPtr.Zero;
        try
        {
            if (!string.IsNullOrEmpty(gamePath))
            {
                pathPointer = Marshal.StringToCoTaskMemUTF8(gamePath);
                var info = new RetroGameInfo { Path = pathPointer, Data = IntPtr.Zero, Size = 0, Meta = IntPtr.Zero };
                gameInfoPointer = Marshal.AllocHGlobal(Marshal.SizeOf<RetroGameInfo>());
                Marshal.StructureToPtr(info, gameInfoPointer, false);
            }

            var loaded = _loadGame(gameInfoPointer);
            _started = loaded;
            if (!loaded)
            {
                return new CoreRunResult(false, 0, 0, 0, 0, 0, "the core refused the game");
            }

            AvInfo = ReadAvInfo();
            return new CoreRunResult(true, 0, 0, 0, 0, 0, null)
            {
                Fps = AvInfo.Fps,
                SampleRate = AvInfo.SampleRate,
            };
        }
        finally
        {
            if (gameInfoPointer != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(gameInfoPointer);
            }

            if (pathPointer != IntPtr.Zero)
            {
                Marshal.FreeCoTaskMem(pathPointer);
            }

            // The game is loaded and the core has built its GL objects. Let the context go so the
            // thread that runs the core can take it: a context belongs to one thread at a time.
            Graphics?.ReleaseCurrent();
            _graphicsThread = 0;
        }
    }

    /// <summary>Runs the loaded core headless for a number of frames.</summary>
    public CoreRunResult Run(int frames)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(frames);

        if (!_started)
        {
            return new CoreRunResult(false, frames, 0, 0, 0, 0, "the core is not loaded");
        }

        // The core runs on the caller's thread, and a GL context is only usable on the thread that
        // made it current: the app opens the game on one thread and runs the loop on another.
        if (Graphics is not null && _graphicsThread != Environment.CurrentManagedThreadId)
        {
            Graphics.MakeCurrent();
            _graphicsThread = Environment.CurrentManagedThreadId;
        }

        for (var i = 0; i < frames && !ShutdownRequested; i++)
        {
            _run();
        }

        return new CoreRunResult(
            true,
            frames,
            _framesDelivered,
            (int)Math.Min(_audioFrames, int.MaxValue),
            _lastWidth,
            _lastHeight,
            null,
            (int)Math.Min(_input.Polls, int.MaxValue))
        {
            Fps = AvInfo.Fps,
            SampleRate = AvInfo.SampleRate,
        };
    }

    /// <summary>Starts the core and runs it for a number of frames in one call.</summary>
    public CoreRunResult Run(string? gamePath, int frames)
    {
        var started = Start(gamePath);
        return started.Loaded ? Run(frames) : started;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        try
        {
            if (_started)
            {
                _unloadGame();
            }
        }
        finally
        {
            if (_initialized)
            {
                _deinit();
            }

            NativeLibrary.Free(_handle);
        }
    }

    /// <summary>How many bytes of battery save the loaded game keeps in memory.</summary>
    public int SaveRamSize => _started ? (int)_getMemorySize(MemorySaveRam) : 0;

    /// <summary>RETRO_MEMORY_SYSTEM_RAM: the console's own memory, where a game reacts to input.</summary>
    private const uint MemorySystemRam = 2;

    /// <summary>How much system memory the loaded game has, or 0 when the core reports none.</summary>
    public int SystemRamSize => _started ? (int)_getMemorySize(MemorySystemRam) : 0;

    /// <summary>
    /// A copy of the console's memory as it stands. Input proof reads this: a game that received a
    /// button press changes its own memory, and a game that received nothing does not.
    /// </summary>
    public byte[] ReadSystemRam()
    {
        if (!_started || _disposed)
        {
            return Array.Empty<byte>();
        }

        var size = SystemRamSize;
        if (size <= 0)
        {
            return Array.Empty<byte>();
        }

        var pointer = _getMemoryData(MemorySystemRam);
        if (pointer == IntPtr.Zero)
        {
            return Array.Empty<byte>();
        }

        var buffer = new byte[size];
        System.Runtime.InteropServices.Marshal.Copy(pointer, buffer, 0, size);
        return buffer;
    }

    /// <summary>How large a state snapshot is, or 0 when the core cannot make one.</summary>
    public int StateSize => _started ? (int)_serializeSize() : 0;

    /// <summary>
    /// The battery save as it stands in memory. It is a copy: a core that keeps writing while the
    /// caller holds this array cannot change what was read.
    /// </summary>
    public byte[] ReadSaveRam()
    {
        if (!_started)
        {
            return Array.Empty<byte>();
        }

        var size = SaveRamSize;
        var pointer = _getMemoryData(MemorySaveRam);
        if (size <= 0 || pointer == IntPtr.Zero)
        {
            return Array.Empty<byte>();
        }

        var data = new byte[size];
        Marshal.Copy(pointer, data, 0, size);
        return data;
    }

    /// <summary>
    /// Puts a battery save back into the core, so a game continues where it stopped. A save of the
    /// wrong size is refused rather than partly copied: half a save is worse than none.
    /// </summary>
    public bool WriteSaveRam(ReadOnlySpan<byte> data)
    {
        if (!_started || data.IsEmpty)
        {
            return false;
        }

        var size = SaveRamSize;
        var pointer = _getMemoryData(MemorySaveRam);
        if (size <= 0 || pointer == IntPtr.Zero || data.Length != size)
        {
            return false;
        }

        var buffer = data.ToArray();
        Marshal.Copy(buffer, 0, pointer, size);
        return true;
    }

    /// <summary>A state snapshot of the running game, or null when the core cannot make one.</summary>
    public byte[]? SaveState()
    {
        if (!_started)
        {
            return null;
        }

        var size = StateSize;
        if (size <= 0)
        {
            return null;
        }

        var buffer = Marshal.AllocHGlobal(size);
        try
        {
            if (!_serialize(buffer, (nuint)size))
            {
                return null;
            }

            var data = new byte[size];
            Marshal.Copy(buffer, data, 0, size);
            return data;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>Restores a state snapshot. A core that refuses it is reported, not assumed loaded.</summary>
    public bool LoadState(ReadOnlySpan<byte> data)
    {
        if (!_started || data.IsEmpty)
        {
            return false;
        }

        var buffer = Marshal.AllocHGlobal(data.Length);
        try
        {
            var copy = data.ToArray();
            Marshal.Copy(copy, 0, buffer, data.Length);
            return _unserialize(buffer, (nuint)data.Length);
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    private LibretroAvInfo ReadAvInfo()
    {
        try
        {
            var pointer = Marshal.AllocHGlobal(Marshal.SizeOf<RetroSystemAvInfo>());
            try
            {
                _getAvInfo(pointer);
                var info = Marshal.PtrToStructure<RetroSystemAvInfo>(pointer);
                return new LibretroAvInfo(
                    (int)info.Geometry.BaseWidth,
                    (int)info.Geometry.BaseHeight,
                    (int)info.Geometry.MaxWidth,
                    (int)info.Geometry.MaxHeight,
                    info.Timing.Fps,
                    info.Timing.SampleRate);
            }
            finally
            {
                Marshal.FreeHGlobal(pointer);
            }
        }
        catch (Exception ex) when (ex is ArgumentException or AccessViolationException)
        {
            // A core that cannot answer this is not a core that cannot run; it just leaves the
            // timing unknown, and every count that depends on it stays zero instead of guessed.
            return LibretroAvInfo.Unknown;
        }
    }

    private void OnVideoRefresh(IntPtr data, uint width, uint height, nuint pitch)
    {
        _framesDelivered++;
        _lastWidth = (int)width;
        _lastHeight = (int)height;

        // RETRO_HW_FRAME_BUFFER_VALID: the frame is in the graphics context, not in memory, so it is
        // copied out with glReadPixels. BGRX byte order is what XRGB8888 means on the wire.
        if (data == HardwareFrameValid && width > 0 && height > 0)
        {
            // The core drew into whatever framebuffer it was handed before this callback ran. Make
            // sure one exists at this frame's size, then read from the one this frame is actually
            // in: the default framebuffer until a frontend framebuffer exists, ours afterwards.
            var drawnInto = Graphics?.CurrentFramebuffer ?? 0;
            Graphics?.EnsureFramebuffer((int)width, (int)height);
            var pixels = ReadHardwareFrame((int)width, (int)height, drawnInto);
            if (pixels is not null)
            {
                DumpIfAsked(pixels, (int)width, (int)height);
                LastFrame = pixels;
                FrameReady?.Invoke(new LibretroFrame(pixels, (int)width, (int)height, (int)width * 4, LibretroPixelFormat.Xrgb8888));
            }

            return;
        }

        if (data == IntPtr.Zero || width == 0 || height == 0 || pitch == 0)
        {
            return;
        }

        var length = (int)pitch * (int)height;
        var frame = new byte[length];
        Marshal.Copy(data, frame, 0, length);
        LastFrame = frame;
        FrameReady?.Invoke(new LibretroFrame(frame, (int)width, (int)height, (int)pitch, PixelFormat));
    }

    /// <summary>Copies the current framebuffer out of the graphics context, or null if it cannot.</summary>
    private byte[]? ReadHardwareFrame(int width, int height, uint framebuffer)
    {
        if (Graphics is null)
        {
            return null;
        }

        var address = Graphics.GetProcAddress("glReadPixels");
        if (address == IntPtr.Zero)
        {
            return null;
        }

        var readPixels = Marshal.GetDelegateForFunctionPointer<GlReadPixelsDelegate>(address);
        var length = width * height * 4;
        var buffer = Marshal.AllocHGlobal(length);
        try
        {
            // Finish first: glReadPixels on a context that has not finished drawing returns the
            // previous contents, which looks like coloured static rather than a picture.
            var finishAddress = Graphics.GetProcAddress("glFinish");
            if (finishAddress != IntPtr.Zero)
            {
                Marshal.GetDelegateForFunctionPointer<GlFinishDelegate>(finishAddress)();
            }

            Graphics.BindFramebuffer(framebuffer);
            readPixels(0, 0, width, height, GlBgra, GlUnsignedByte, buffer);
            if (framebuffer != 0)
            {
                Graphics.BindFramebuffer(0);
            }

            var frame = new byte[length];
            Marshal.Copy(buffer, frame, 0, length);

            // OpenGL reads bottom row first; the frame surface draws top row first.
            var stride = width * 4;
            var row = new byte[stride];
            var top = 0;
            var bottom = height - 1;
            while (top < bottom)
            {
                Array.Copy(frame, top * stride, row, 0, stride);
                Array.Copy(frame, bottom * stride, frame, top * stride, stride);
                Array.Copy(row, 0, frame, bottom * stride, stride);
                top++;
                bottom--;
            }

            return frame;
        }
        finally
        {
            Marshal.FreeHGlobal(buffer);
        }
    }

    /// <summary>
    /// Writes the frame as a PPM when ZAMAN_DUMP_FRAME names a path, so a picture can be looked at
    /// instead of guessed at. Diagnostic only: without the variable it costs one null check.
    /// </summary>
    private void DumpIfAsked(byte[] bgra, int width, int height)
    {
        var path = Environment.GetEnvironmentVariable("ZAMAN_DUMP_FRAME");
        if (string.IsNullOrEmpty(path) || _framesDelivered % 30 != 0)
        {
            return;
        }

        try
        {
            using var file = File.Create(path);
            var header = System.Text.Encoding.ASCII.GetBytes($"P6\n{width} {height}\n255\n");
            file.Write(header);
            var rgb = new byte[width * height * 3];
            for (var index = 0; index < width * height; index++)
            {
                rgb[index * 3] = bgra[index * 4 + 2];
                rgb[(index * 3) + 1] = bgra[index * 4 + 1];
                rgb[(index * 3) + 2] = bgra[index * 4];
            }

            file.Write(rgb);

            var note = $"{width}x{height} framebuffer={Graphics?.CurrentFramebuffer ?? 0} error={Graphics?.FramebufferError ?? "none"} {Graphics?.Diagnostics() ?? ""}";
            File.WriteAllText(path + ".txt", note);
        }
        catch (IOException)
        {
            // A dump that cannot be written is not a failed game.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private static readonly IntPtr HardwareFrameValid = new(-1);

    private const uint GlBgra = 0x80E1;
    private const uint GlUnsignedByte = 0x1401;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlFinishDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlReadPixelsDelegate(int x, int y, int width, int height, uint format, uint type, IntPtr pixels);

    private void OnAudioSample(short left, short right)
    {
        _audioFrames++;
        _audio?.PushSample(left, right);
    }

    private nuint OnAudioSampleBatch(IntPtr data, nuint frames)
    {
        _audioFrames += (long)frames;
        if (frames > 0 && data != IntPtr.Zero)
        {
            _audio?.Push(data, (int)Math.Min(frames, int.MaxValue));
        }

        return frames;
    }

    private T Load<T>(string export) where T : Delegate
    {
        if (!NativeLibrary.TryGetExport(_handle, export, out var pointer))
        {
            throw new MissingMethodException($"the core does not export {export}");
        }

        return Marshal.GetDelegateForFunctionPointer<T>(pointer);
    }

    private T Call<T>(string export) where T : Delegate => Load<T>(export);

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroGameInfo
    {
        public IntPtr Path;
        public IntPtr Data;
        public nuint Size;
        public IntPtr Meta;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroGameGeometry
    {
        public uint BaseWidth;
        public uint BaseHeight;
        public uint MaxWidth;
        public uint MaxHeight;
        public float AspectRatio;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroSystemTiming
    {
        public double Fps;
        public double SampleRate;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroSystemAvInfo
    {
        public RetroGameGeometry Geometry;
        public RetroSystemTiming Timing;
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate bool RetroEnvironmentDelegate(uint command, IntPtr data);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroVideoRefreshDelegate(IntPtr data, uint width, uint height, nuint pitch);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroAudioSampleDelegate(short left, short right);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint RetroAudioSampleBatchDelegate(IntPtr data, nuint frames);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroInputPollDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate short RetroInputStateDelegate(uint port, uint device, uint index, uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetEnvironmentDelegate(RetroEnvironmentDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetVideoRefreshDelegate(RetroVideoRefreshDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetAudioSampleDelegate(RetroAudioSampleDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetAudioSampleBatchDelegate(RetroAudioSampleBatchDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetInputPollDelegate(RetroInputPollDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroSetInputStateDelegate(RetroInputStateDelegate callback);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroInitDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroDeinitDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate bool RetroLoadGameDelegate(IntPtr gameInfo);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroUnloadGameDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroRunDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroGetSystemAvInfoDelegate(IntPtr info);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr RetroGetMemoryDataDelegate(uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint RetroGetMemorySizeDelegate(uint id);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nuint RetroSerializeSizeDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private delegate bool RetroSerializeDelegate(IntPtr data, nuint size);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.U1)]
    private delegate bool RetroUnserializeDelegate(IntPtr data, nuint size);
}
