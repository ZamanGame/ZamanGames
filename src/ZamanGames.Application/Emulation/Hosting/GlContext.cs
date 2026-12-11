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
    }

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
            return OperatingSystem.IsWindows() ? TryCreateWindows() : TryCreateLinux();
        }
        catch (DllNotFoundException)
        {
            return null;
        }
        catch (EntryPointNotFoundException)
        {
            return null;
        }
    }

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

    public void Dispose()
    {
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
            return null;
        }

        var deviceContext = GetDC(window);
        if (deviceContext == IntPtr.Zero)
        {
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
        if (format == 0 || !SetPixelFormat(deviceContext, format, ref descriptor))
        {
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        var context = WglCreateContext(deviceContext);
        if (context == IntPtr.Zero || !WglMakeCurrent(deviceContext, context))
        {
            ReleaseDC(window, deviceContext);
            DestroyWindow(window);
            return null;
        }

        return new GlContext(deviceContext, IntPtr.Zero, context, window);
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

    [DllImport("gdi32.dll", EntryPoint = "ChoosePixelFormat")]
    private static extern int ChoosePixelFormat(IntPtr deviceContext, ref PixelFormatDescriptor descriptor);

    [DllImport("gdi32.dll", EntryPoint = "SetPixelFormat")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetPixelFormat(IntPtr deviceContext, int format, ref PixelFormatDescriptor descriptor);

    [DllImport("opengl32.dll", EntryPoint = "wglCreateContext")]
    private static extern IntPtr WglCreateContext(IntPtr deviceContext);

    [DllImport("opengl32.dll", EntryPoint = "wglMakeCurrent")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WglMakeCurrent(IntPtr deviceContext, IntPtr context);

    [DllImport("opengl32.dll", EntryPoint = "wglDeleteContext")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WglDeleteContext(IntPtr context);

    [DllImport("opengl32.dll", EntryPoint = "wglGetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr WglGetProcAddress(string name);

    [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string module);

    [DllImport("kernel32.dll", EntryPoint = "GetProcAddress", CharSet = CharSet.Ansi)]
    private static extern IntPtr WindowsGetProcAddress(IntPtr module, string name);
}
