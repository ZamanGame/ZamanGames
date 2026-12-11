using System.Runtime.InteropServices;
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

    private bool _initialized;
    private bool _started;
    private bool _disposed;
    private int _framesDelivered;
    private long _audioFrames;
    private int _lastWidth;
    private int _lastHeight;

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
    public IReadOnlyCollection<uint> DeclinedCommands => _environmentState.DeclinedCommands;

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
}
