using System.IO;
using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation.Hosting;

/// <summary>
/// A hidden OpenGL context for a core that draws through the graphics driver instead of into a
/// memory buffer. Flycast asks its frontend for one and refuses the game without it; RetroArch gave
/// it GL 4.5 on this machine and it ran.
///
/// The context is offscreen - a pbuffer on Linux, a hidden window on Windows - because nothing here
/// is shown: the frame is read back into the same buffer the software cores fill. The window is full
/// size and never shown: a one-pixel window clips everything a core draws into the default
/// framebuffer, which reads back as coloured noise.
/// </summary>
public sealed class GlContext : IDisposable
{
    private GlContext(IntPtr display, IntPtr surface, IntPtr context, IntPtr window)
    {
        Display = display;
        Surface = surface;
        Context = context;
        Window = window;
        CreatedOnThread = Environment.CurrentManagedThreadId;
    }

    /// <summary>The thread that made this context, which is the only one that can hold it.</summary>
    public int CreatedOnThread { get; }

    private IntPtr Display { get; }

    private IntPtr Surface { get; }

    private IntPtr Context { get; }

    private IntPtr Window { get; }

    /// <summary>
    /// A context if this machine can give one, otherwise null. A machine without a graphics driver
    /// is a normal case, not a crash: the caller says so in Arabic on the details screen.
    /// </summary>
    public static GlContext? TryCreate()
    {
        try
        {
            var context = OperatingSystem.IsWindows() ? TryCreateWindows() : TryCreateLinux();
            if (context is null && string.IsNullOrEmpty(CreationError))
            {
                CreationError = "the platform gave no context";
            }

            return context;
        }
        catch (DllNotFoundException ex)
        {
            CreationError = $"no driver library: {ex.Message}";
            return null;
        }
        catch (EntryPointNotFoundException ex)
        {
            CreationError = $"no entry point: {ex.Message}";
            return null;
        }
    }

    /// <summary>
    /// Why the last attempt to make a context failed, step by step. A machine that cannot give one is
    /// a normal case, but "none" alone says nothing about which step refused.
    /// </summary>
    public static string CreationError { get; private set; } = "";

    /// <summary>The address of a GL function, for the core's own loading of extensions.</summary>
    public IntPtr GetProcAddress(string name)
    {
        ArgumentException.ThrowIfNullOrEmpty(name);

        if (OperatingSystem.IsWindows())
        {
            var address = WglGetProcAddress(name);
            return address != IntPtr.Zero ? address : GetModuleHandle("opengl32.dll") is var module && module != IntPtr.Zero
                ? WindowsGetProcAddress(module, name)
                : IntPtr.Zero;
        }

        return EglGetProcAddress(name);
    }

    private readonly Dictionary<string, Delegate> _entryPoints = new(StringComparer.Ordinal);

    private uint _framebuffer;
    private uint _framebufferTexture;
    private int _framebufferWidth;
    private int _framebufferHeight;

    /// <summary>The framebuffer a hardware-rendered core draws into, or zero before one is made.</summary>
    public uint CurrentFramebuffer => _framebuffer;

    /// <summary>Why the last framebuffer operation did not work, or null when it did.</summary>
    public string? FramebufferError { get; private set; }

    /// <summary>
    /// What the driver says about this context and where the framebuffer entry points live, in one
    /// line, so a difference between two processes can be seen instead of guessed.
    /// </summary>
    public string Diagnostics()
    {
        var version = "-";
        var renderer = "-";
        var versionAddress = GetProcAddress("glGetString");
        if (versionAddress != IntPtr.Zero)
        {
            var getString = Marshal.GetDelegateForFunctionPointer<GlGetStringDelegate>(versionAddress);
            version = ReadString(getString(GlVersion));
            renderer = ReadString(getString(GlRenderer));
        }

        var current = MakeCurrent();
        var lastError = current ? 0 : Marshal.GetLastWin32Error();
        var wglGen = OperatingSystem.IsWindows() ? WglGetProcAddress("glGenFramebuffers") : IntPtr.Zero;
        var module = GetModuleHandle("opengl32.dll");
        var modulePath = LoadedModulePath(module);
        var gen = GetProcAddress("glGenFramebuffers");
        return $"current={current} err={lastError} madeOn={CreatedOnThread} now={Environment.CurrentManagedThreadId} gl={version} renderer={renderer} gen={gen.ToInt64():x} wgl={wglGen.ToInt64():x} opengl32={modulePath}";
    }

    /// <summary>
    /// The file a loaded module actually came from. Windows resolves a few names from its own list
    /// before it looks beside the executable, so a DLL copied next to the app is not proof that the
    /// process loaded it; the path is.
    /// </summary>
    private static string LoadedModulePath(IntPtr module)
    {
        if (module == IntPtr.Zero || !OperatingSystem.IsWindows())
        {
            return "-";
        }

        var buffer = new char[512];
        var length = GetModuleFileName(module, buffer, buffer.Length);
        return length <= 0 ? "-" : new string(buffer, 0, (int)length);
    }

    private static string ReadString(IntPtr pointer) =>
        pointer == IntPtr.Zero ? "-" : Marshal.PtrToStringAnsi(pointer) ?? "-";

    private const uint GlVersion = 0x1F02;
    private const uint GlRenderer = 0x1F01;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate IntPtr GlGetStringDelegate(uint name);

    /// <summary>
    /// A framebuffer this frontend owns, sized to the frame the core reports, so the core draws into
    /// a rectangle the frontend controls. A core left on the window's default framebuffer draws at a
    /// size the frontend never asked for: that is why the Linux pbuffer, already the size of the
    /// frame, reads back a real picture while the Windows window read back noise. The first call
    /// creates it; a call with a new frame size replaces it. Returns zero if the driver cannot.
    /// </summary>
    public uint EnsureFramebuffer(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return _framebuffer;
        }

        if (_framebuffer != 0 && width == _framebufferWidth && height == _framebufferHeight)
        {
            return _framebuffer;
        }

        ReleaseFramebuffer();

        uint texture = 0;
        uint framebuffer = 0;
        try
        {
            var genTextures = EntryPoint<GlGenTexturesDelegate>("glGenTextures");
            var bindTexture = EntryPoint<GlBindTextureDelegate>("glBindTexture");
            var texImage = EntryPoint<GlTexImage2DDelegate>("glTexImage2D");
            var texParameter = EntryPoint<GlTexParameteriDelegate>("glTexParameteri");
            var genFramebuffers = EntryPoint<GlGenFramebuffersDelegate>("glGenFramebuffers");
            var bindFramebuffer = EntryPoint<GlBindFramebufferDelegate>("glBindFramebuffer");
            var attach = EntryPoint<GlFramebufferTexture2DDelegate>("glFramebufferTexture2D");
            var status = EntryPoint<GlCheckFramebufferStatusDelegate>("glCheckFramebufferStatus");

            genTextures(1, ref texture);
            bindTexture(GlTexture2D, texture);
            texImage(GlTexture2D, 0, GlRgba8, width, height, 0, GlRgba, GlUnsignedByte, IntPtr.Zero);
            texParameter(GlTexture2D, GlTextureMinFilter, GlLinear);
            texParameter(GlTexture2D, GlTextureMagFilter, GlLinear);

            genFramebuffers(1, ref framebuffer);
            bindFramebuffer(GlFramebufferTarget, framebuffer);
            attach(GlFramebufferTarget, GlColorAttachment0, GlTexture2D, texture, 0);
            var complete = status(GlFramebufferTarget) == GlFramebufferComplete;

            bindFramebuffer(GlFramebufferTarget, 0);
            bindTexture(GlTexture2D, 0);

            if (!complete)
            {
                DeleteFramebuffer(framebuffer, texture);
                return 0;
            }

            _framebuffer = framebuffer;
            _framebufferTexture = texture;
            _framebufferWidth = width;
            _framebufferHeight = height;
            return framebuffer;
        }
        catch (EntryPointNotFoundException ex)
        {
            FramebufferError = $"framebuffer: {ex.Message}";
            DeleteFramebuffer(framebuffer, texture);
            return 0;
        }
    }

    /// <summary>
    /// Binds a framebuffer for reading. Zero is the context's own default and needs no call, and a
    /// driver that does not offer the entry point is not an error: the frame then comes from
    /// whatever the context already has bound.
    /// </summary>
    public void BindFramebuffer(uint framebuffer)
    {
        if (framebuffer == 0)
        {
            return;
        }

        try
        {
            EntryPoint<GlBindFramebufferDelegate>("glBindFramebuffer")(GlFramebufferTarget, framebuffer);
        }
        catch (EntryPointNotFoundException ex)
        {
            // Nothing to do but say so: the readback falls back to the bound framebuffer.
            FramebufferError = $"bind: {ex.Message}";
        }
    }

    private void ReleaseFramebuffer()
    {
        if (_framebuffer == 0 && _framebufferTexture == 0)
        {
            return;
        }

        DeleteFramebuffer(_framebuffer, _framebufferTexture);
        _framebuffer = 0;
        _framebufferTexture = 0;
        _framebufferWidth = 0;
        _framebufferHeight = 0;
    }

    private void DeleteFramebuffer(uint framebuffer, uint texture)
    {
        try
        {
            if (framebuffer != 0)
            {
                EntryPoint<GlGenFramebuffersDelegate>("glDeleteFramebuffers")(1, ref framebuffer);
            }

            if (texture != 0)
            {
                EntryPoint<GlGenTexturesDelegate>("glDeleteTextures")(1, ref texture);
            }
        }
        catch (EntryPointNotFoundException)
        {
            // A driver that will not delete them still gives back the context on exit.
        }
    }

    private T EntryPoint<T>(string name)
        where T : Delegate
    {
        if (_entryPoints.TryGetValue(name, out var cached))
        {
            return (T)cached;
        }

        var address = GetProcAddress(name);
        if (address == IntPtr.Zero)
        {
            throw new EntryPointNotFoundException(name);
        }

        var created = Marshal.GetDelegateForFunctionPointer<T>(address);
        _entryPoints[name] = created;
        return created;
    }

    /// <summary>
    /// Makes this context current on the calling thread. A GL context belongs to the thread that
    /// made it current, and the app runs the core on its own loop thread while the context was made
    /// on the one that opened the game; without this the core's GL calls and the readback hit a
    /// context that is not current, which reads back as noise or resolves no entry point at all.
    /// </summary>
    public bool MakeCurrent()
    {
        if (OperatingSystem.IsWindows())
        {
            // On Windows the device context is held in Display: the Windows factory puts the DC
            // there and leaves Surface empty, which is why making this context current silently
            // did nothing until the two were told apart.
            var deviceContext = Surface != IntPtr.Zero ? Surface : Display;
            return deviceContext != IntPtr.Zero && Context != IntPtr.Zero && WglMakeCurrent(deviceContext, Context);
        }

        return Display != IntPtr.Zero && Surface != IntPtr.Zero && Context != IntPtr.Zero &&
               EglMakeCurrent(Display, Surface, Surface, Context);
    }

    /// <summary>
    /// Releases this context from the calling thread. A GL context can be current on only one
    /// thread at a time, so a context made current while the game loads has to be let go before the
    /// thread that runs the core can take it; otherwise every later GL call reads a context that is
    /// not current, which is what a screen of coloured noise is.
    /// </summary>
    public void ReleaseCurrent()
    {
        if (OperatingSystem.IsWindows())
        {
            WglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
            return;
        }

        if (Display != IntPtr.Zero)
        {
            EglMakeCurrent(Display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        ReleaseFramebuffer();

        if (OperatingSystem.IsWindows())
        {
            if (Context != IntPtr.Zero)
            {
                WglMakeCurrent(IntPtr.Zero, IntPtr.Zero);
                WglDeleteContext(Context);
            }

            if (Window != IntPtr.Zero)
            {
                DestroyWindow(Window);
            }

            return;
        }

        if (Display != IntPtr.Zero)
        {
            EglMakeCurrent(Display, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (Context != IntPtr.Zero)
            {
                EglDestroyContext(Display, Context);
            }

            if (Surface != IntPtr.Zero)
            {
                EglDestroySurface(Display, Surface);
            }

            EglTerminate(Display);
        }
    }

    // ---- Linux: EGL with a pbuffer surface -------------------------------------------------

    private const int EglOpenGlApi = 0x30A2;
    private const int EglPbufferBit = 0x0001;
    private const int EglRenderableType = 0x3040;
    private const int EglOpenGlBit = 0x0008;
    private const int EglWidth = 0x3057;
    private const int EglHeight = 0x3056;
    private const int EglNone = 0x3038;

    private static GlContext? TryCreateLinux()
    {
        var display = EglGetDisplay(IntPtr.Zero);
        if (display == IntPtr.Zero || !EglInitialize(display, out _, out _))
        {
            return null;
        }

        if (!EglBindAPI(EglOpenGlApi))
        {
            EglTerminate(display);
            return null;
        }

        var attributes = new[] { EglRenderableType, EglOpenGlBit, EglNone };
        if (!EglChooseConfig(display, attributes, out var config, 1, out var count) || count < 1)
        {
            EglTerminate(display);
            return null;
        }

        var surfaceAttributes = new[] { EglWidth, 640, EglHeight, 480, EglNone };
        var surface = EglCreatePbufferSurface(display, config, surfaceAttributes);
        if (surface == IntPtr.Zero)
        {
            EglTerminate(display);
            return null;
        }

        var context = EglCreateContext(display, config, IntPtr.Zero, new[] { EglNone });
        if (context == IntPtr.Zero || !EglMakeCurrent(display, surface, surface, context))
        {
            EglDestroySurface(display, surface);
            EglTerminate(display);
            return null;
        }

        return new GlContext(display, surface, context, IntPtr.Zero);
    }

    // ---- Windows: WGL on a hidden window ---------------------------------------------------

    private const int WsPopup = unchecked((int)0x80000000);
    private const int PixelFormatDoubleBuffer = 0x00000001;
    private const int PixelFormatSupportOpenGl = 0x00000020;
    private const int PixelFormatDrawToWindow = 0x00000004;

    private static GlContext? TryCreateWindows()
    {
        PreloadLocalOpenGl();
        return TryCreateWindowsCore();
    }

    /// <summary>
    /// Loads an OpenGL implementation that ships beside the executable before anything else asks for
    /// "opengl32.dll", so the process gets the software renderer the app was given rather than the
    /// system's own. Windows resolves a bare library name to the system copy once it is loaded, and a
    /// machine with no graphics driver has only the built-in OpenGL 1.1 that no Dreamcast core can
    /// use. A missing local copy is not an error: the system one is then the only choice.
    /// </summary>
    private static void PreloadLocalOpenGl()
    {
        try
        {
            var local = Path.Combine(AppContext.BaseDirectory, "opengl32.dll");
            if (!File.Exists(local))
            {
                return;
            }

            var module = LoadLibrary(local);
            PreloadedOpenGl = module == IntPtr.Zero
                ? $"could not load {local} ({Marshal.GetLastWin32Error()})"
                : LoadedModulePath(module);
        }
        catch (IOException ex)
        {
            PreloadedOpenGl = ex.Message;
        }
        catch (UnauthorizedAccessException ex)
        {
            PreloadedOpenGl = ex.Message;
        }
    }

    /// <summary>What the local OpenGL preload did, or an empty string when there was nothing to do.</summary>
    public static string PreloadedOpenGl { get; private set; } = "";

    private static GlContext? TryCreateWindowsCore()
    {
        var window = CreateWindowEx(
            0,
            "STATIC",
            "Zaman core host",
            WsPopup,
            0,
            0,
            1920,
            1080,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero,
            IntPtr.Zero);

        if (window == IntPtr.Zero)
        {
            CreationError = $"CreateWindowEx failed ({Marshal.GetLastWin32Error()})";
            return null;
        }

        var deviceContext = GetDC(window);
        if (deviceContext == IntPtr.Zero)
        {
            CreationError = "GetDC failed";
            DestroyWindow(window);
            return null;
        }

        var descriptor = new PixelFormatDescriptor
        {
            Size = (ushort)Marshal.SizeOf<PixelFormatDescriptor>(),
            Version = 1,
            Flags = PixelFormatDrawToWindow | PixelFormatSupportOpenGl | PixelFormatDoubleBuffer,
            ColorBits = 32,
            DepthBits = 24,
            StencilBits = 8,
        };

        var format = ChoosePixelFormat(deviceContext, ref descriptor);
        if (format == 0)
        {
            CreationError = "ChoosePixelFormat found no format";
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        if (!SetPixelFormat(deviceContext, format, ref descriptor))
        {
            CreationError = $"SetPixelFormat failed ({Marshal.GetLastWin32Error()})";
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        var context = WglCreateContext(deviceContext);
        if (context == IntPtr.Zero)
        {
            CreationError = $"wglCreateContext failed ({Marshal.GetLastWin32Error()}) using {LoadedModulePath(GetModuleHandle("opengl32.dll"))} preload={PreloadedOpenGl}";
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        if (!WglMakeCurrent(deviceContext, context))
        {
            CreationError = $"wglMakeCurrent failed ({Marshal.GetLastWin32Error()})";
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        return new GlContext(deviceContext, deviceContext, context, window);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PixelFormatDescriptor
    {
        public ushort Size;
        public ushort Version;
        public uint Flags;
        public byte PixelType;
        public byte ColorBits;
        public byte RedBits;
        public byte RedShift;
        public byte GreenBits;
        public byte GreenShift;
        public byte BlueBits;
        public byte BlueShift;
        public byte AlphaBits;
        public byte AlphaShift;
        public byte AccumBits;
        public byte AccumRedBits;
        public byte AccumGreenBits;
        public byte AccumBlueBits;
        public byte AccumAlphaBits;
        public byte DepthBits;
        public byte StencilBits;
        public byte AuxBuffers;
        public byte LayerType;
        public byte Reserved;
        public uint LayerMask;
        public uint VisibleMask;
        public uint DamageMask;
    }

    // ---- Framebuffer objects -----------------------------------------------------------------

    private const uint GlTexture2D = 0x0DE1;
    private const uint GlRgba = 0x1908;
    private const uint GlUnsignedByte = 0x1401;
    private const int GlRgba8 = 0x8058;
    private const uint GlTextureMinFilter = 0x2801;
    private const uint GlTextureMagFilter = 0x2800;
    private const int GlLinear = 0x2601;
    private const uint GlFramebufferTarget = 0x8D40;
    private const uint GlColorAttachment0 = 0x8CE0;
    private const uint GlFramebufferComplete = 0x8CD5;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGenTexturesDelegate(int count, ref uint textures);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlBindTextureDelegate(uint target, uint texture);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlTexImage2DDelegate(uint target, int level, int internalFormat, int width, int height, int border, uint format, uint type, IntPtr pixels);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlTexParameteriDelegate(uint target, uint parameter, int value);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlGenFramebuffersDelegate(int count, ref uint framebuffers);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlBindFramebufferDelegate(uint target, uint framebuffer);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void GlFramebufferTexture2DDelegate(uint target, uint attachment, uint textureTarget, uint texture, int level);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint GlCheckFramebufferStatusDelegate(uint target);

    [DllImport("libEGL.so.1", EntryPoint = "eglGetDisplay")]
    private static extern IntPtr EglGetDisplay(IntPtr nativeDisplay);

    [DllImport("libEGL.so.1", EntryPoint = "eglInitialize")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglInitialize(IntPtr display, out int major, out int minor);

    [DllImport("libEGL.so.1", EntryPoint = "eglBindAPI")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglBindAPI(int api);

    [DllImport("libEGL.so.1", EntryPoint = "eglChooseConfig")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglChooseConfig(IntPtr display, int[] attributes, out IntPtr config, int configSize, out int numConfig);

    [DllImport("libEGL.so.1", EntryPoint = "eglCreatePbufferSurface")]
    private static extern IntPtr EglCreatePbufferSurface(IntPtr display, IntPtr config, int[] attributes);

    [DllImport("libEGL.so.1", EntryPoint = "eglCreateContext")]
    private static extern IntPtr EglCreateContext(IntPtr display, IntPtr config, IntPtr shareContext, int[] attributes);

    [DllImport("libEGL.so.1", EntryPoint = "eglMakeCurrent")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglMakeCurrent(IntPtr display, IntPtr draw, IntPtr read, IntPtr context);

    [DllImport("libEGL.so.1", EntryPoint = "eglDestroyContext")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglDestroyContext(IntPtr display, IntPtr context);

    [DllImport("libEGL.so.1", EntryPoint = "eglDestroySurface")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglDestroySurface(IntPtr display, IntPtr surface);

    [DllImport("libEGL.so.1", EntryPoint = "eglTerminate")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool EglTerminate(IntPtr display);

    [DllImport("libEGL.so.1", EntryPoint = "eglGetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr EglGetProcAddress(string name);

    [DllImport("user32.dll", EntryPoint = "CreateWindowExW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowEx(
        int exStyle,
        string className,
        string windowName,
        int style,
        int x,
        int y,
        int width,
        int height,
        IntPtr parent,
        IntPtr menu,
        IntPtr instance,
        IntPtr param);

    [DllImport("user32.dll", EntryPoint = "DestroyWindow")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "GetDC")]
    private static extern IntPtr GetDC(IntPtr window);

    [DllImport("user32.dll", EntryPoint = "ReleaseDC")]
    private static extern int ReleaseDC(IntPtr window, IntPtr deviceContext);

    [DllImport("gdi32.dll", EntryPoint = "ChoosePixelFormat", SetLastError = true)]
    private static extern int ChoosePixelFormat(IntPtr deviceContext, ref PixelFormatDescriptor descriptor);

    [DllImport("gdi32.dll", EntryPoint = "SetPixelFormat", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetPixelFormat(IntPtr deviceContext, int format, ref PixelFormatDescriptor descriptor);

    [DllImport("opengl32.dll", EntryPoint = "wglCreateContext", SetLastError = true)]
    private static extern IntPtr WglCreateContext(IntPtr deviceContext);

    [DllImport("opengl32.dll", EntryPoint = "wglMakeCurrent", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WglMakeCurrent(IntPtr deviceContext, IntPtr context);

    [DllImport("opengl32.dll", EntryPoint = "wglDeleteContext")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WglDeleteContext(IntPtr context);

    [DllImport("opengl32.dll", EntryPoint = "wglGetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr WglGetProcAddress(string name);

    [DllImport("kernel32.dll", EntryPoint = "LoadLibraryW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr LoadLibrary(string path);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleFileNameW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern uint GetModuleFileName(IntPtr module, [Out] char[] buffer, int size);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string module);

    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr WindowsGetProcAddress(IntPtr module, string name);
}
