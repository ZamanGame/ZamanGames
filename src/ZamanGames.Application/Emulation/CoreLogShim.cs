using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation;

/// <summary>
/// The C log shim, when the build shipped one. A core logs with printf-style arguments, and managed
/// code cannot walk a C va_list: without this every message arrives as its bare format string and a
/// core that dies leaves no words behind. The shim is compiled by the Windows CI job with the
/// compiler already on the runner; when it is absent the frontend keeps its own callback.
/// </summary>
internal static class CoreLogShim
{
    private const string Library = "corelog";

    private static readonly Lazy<IntPtr> Exported = new(Resolve, isThreadSafe: true);

    /// <summary>The shim's printf entry point, or null when there is no shim beside the executable.</summary>
    public static IntPtr? Pointer => Exported.Value == IntPtr.Zero ? null : Exported.Value;

    private static IntPtr Resolve()
    {
        try
        {
            var module = NativeLibrary.Load(Library);
            var entry = NativeLibrary.GetExport(module, "zaman_corelog_printf");
            var setSink = NativeLibrary.GetExport(module, "zaman_corelog_set_sink");
            if (setSink != IntPtr.Zero)
            {
                Marshal.GetDelegateForFunctionPointer<SetSinkDelegate>(setSink)(
                    Marshal.GetFunctionPointerForDelegate(Receive));
            }

            return entry;
        }
        catch (DllNotFoundException)
        {
            return IntPtr.Zero;
        }
        catch (EntryPointNotFoundException)
        {
            return IntPtr.Zero;
        }
    }

    private static readonly ReceiveDelegate Receive = OnShimLog;

    private static void OnShimLog(uint level, IntPtr text)
    {
        var message = text == IntPtr.Zero ? "" : Marshal.PtrToStringUTF8(text) ?? "";
        LibretroEnvironment.ForwardCoreLog(level, message);
    }

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void SetSinkDelegate(IntPtr sink);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void ReceiveDelegate(uint level, IntPtr text);
}
