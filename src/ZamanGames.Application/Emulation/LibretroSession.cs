using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation;

/// <summary>What one headless run of a core produced.</summary>
public sealed record CoreRunResult(
    bool Loaded,
    int FramesRequested,
    int FramesDelivered,
    int AudioFrames,
    int LastFrameWidth,
    int LastFrameHeight,
    string? Error);

/// <summary>
/// A headless libretro session: it hands a core the callbacks a frontend must provide, inits it,
/// loads a game, runs a number of frames and tears everything down. Video frames and audio samples
/// are counted and the last frame is kept in memory; nothing is drawn on screen and no sound is
/// played, because this exists to prove the ABI end to end before a renderer is built.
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
    private readonly IntPtr _handle;
    private readonly RetroInitDelegate _init;
    private readonly RetroDeinitDelegate _deinit;
    private readonly RetroLoadGameDelegate _loadGame;
    private readonly RetroUnloadGameDelegate _unloadGame;
    private readonly RetroRunDelegate _run;

    private bool _initialized;
    private bool _started;
    private bool _disposed;
    private int _framesDelivered;
    private long _audioFrames;
    private int _lastWidth;
    private int _lastHeight;

    private LibretroSession(IntPtr handle, string directory, string language)
    {
        _handle = handle;
        SystemDirectory = directory;
        SaveDirectory = directory;

        _environmentState = new LibretroEnvironment(directory, directory, language);
        _environment = (command, data) => _environmentState.Handle(command, data);
        _videoRefresh = OnVideoRefresh;
        _audioSample = (_, _) => { };
        _audioSampleBatch = OnAudioSampleBatch;
        _inputPoll = () => { };
        _inputState = (_, _, _, _) => 0;

        _init = Load<RetroInitDelegate>("retro_init");
        _deinit = Load<RetroDeinitDelegate>("retro_deinit");
        _loadGame = Load<RetroLoadGameDelegate>("retro_load_game");
        _unloadGame = Load<RetroUnloadGameDelegate>("retro_unload_game");
        _run = Load<RetroRunDelegate>("retro_run");

        Call<RetroSetEnvironmentDelegate>("retro_set_environment")(_environment);
        Call<RetroSetVideoRefreshDelegate>("retro_set_video_refresh")(_videoRefresh);
        Call<RetroSetAudioSampleDelegate>("retro_set_audio_sample")(_audioSample);
        Call<RetroSetAudioSampleBatchDelegate>("retro_set_audio_sample_batch")(_audioSampleBatch);
        Call<RetroSetInputPollDelegate>("retro_set_input_poll")(_inputPoll);
        Call<RetroSetInputStateDelegate>("retro_set_input_state")(_inputState);
    }

    public string SystemDirectory { get; }

    public string SaveDirectory { get; }

    /// <summary>The pixel format the core settled on, which a renderer must convert from.</summary>
    public LibretroPixelFormat PixelFormat => _environmentState.PixelFormat;

    /// <summary>Environment commands the core asked for that are not implemented yet.</summary>
    public IReadOnlyList<uint> DeclinedCommands => _environmentState.DeclinedCommands;

    /// <summary>Set by a core that asked the frontend to shut down.</summary>
    public bool ShutdownRequested => _environmentState.ShutdownRequested;

    /// <summary>The last frame the core handed over, as raw bytes in the core's own pixel format.</summary>
    public byte[] LastFrame { get; private set; } = Array.Empty<byte>();

    /// <summary>
    /// Raised for every frame the core delivers, so a renderer can draw it. The frame is handed
    /// over with its own pitch and the negotiated pixel format; converting it is the renderer's job.
    /// </summary>
    public event Action<LibretroFrame>? FrameReady;

    public static LibretroSession Open(string corePath, string workingDirectory, string language = "ar")
    {
        var handle = NativeLibrary.Load(corePath);
        try
        {
            return new LibretroSession(handle, workingDirectory, language);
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
            return loaded
                ? new CoreRunResult(true, 0, 0, 0, 0, 0, null)
                : new CoreRunResult(false, 0, 0, 0, 0, 0, "the core refused the game");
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
            null);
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

    private void OnVideoRefresh(IntPtr data, uint width, uint height, nuint pitch)
    {
        _framesDelivered++;
        _lastWidth = (int)width;
        _lastHeight = (int)height;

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

    private nuint OnAudioSampleBatch(IntPtr data, nuint frames)
    {
        _audioFrames += (long)frames;
        return frames;
    }

    private static void WriteString(IntPtr data, string value)
    {
        if (data == IntPtr.Zero)
        {
            return;
        }

        var pointer = Marshal.StringToCoTaskMemUTF8(value);
        Marshal.WriteIntPtr(data, pointer);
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
}
