using System.Runtime.InteropServices;

namespace ZamanGames.Application.Emulation;

public enum CoreProbeStatus
{
    /// <summary>The library loaded, answered the libretro API call and reported its own identity.</summary>
    Verified = 0,
    FileMissing = 1,
    LoadFailed = 2,
    NotALibretroCore = 3,
    UnsupportedApiVersion = 4,
}

/// <summary>What a core says about itself when it is asked, or why it could not be asked.</summary>
public sealed record CoreProbeResult(
    CoreProbeStatus Status,
    int ApiVersion,
    string LibraryName,
    string LibraryVersion,
    string ValidExtensions,
    bool NeedsFullPath,
    bool BlocksExtract,
    string? Error)
{
    public bool IsVerified => Status == CoreProbeStatus.Verified;

    public static CoreProbeResult Failure(CoreProbeStatus status, string? error) =>
        new(status, 0, string.Empty, string.Empty, string.Empty, false, false, error);
}

/// <summary>
/// Asks a libretro core to identify itself: loads the library, calls <c>retro_api_version</c> and
/// <c>retro_get_system_info</c>, then unloads it. No callback is registered and no game is loaded,
/// so a probe proves the file is a libretro core that answers, nothing more. A core that fails a
/// probe is reported with the reason instead of being assumed good.
/// </summary>
public sealed class LibretroCoreProbe
{
    /// <summary>The libretro API version this frontend is written against.</summary>
    public const int SupportedApiVersion = 1;

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate uint RetroApiVersionDelegate();

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void RetroGetSystemInfoDelegate(ref RetroSystemInfo info);

    [StructLayout(LayoutKind.Sequential)]
    private struct RetroSystemInfo
    {
        public IntPtr LibraryName;
        public IntPtr LibraryVersion;
        public IntPtr ValidExtensions;

        [MarshalAs(UnmanagedType.U1)]
        public bool NeedFullpath;

        [MarshalAs(UnmanagedType.U1)]
        public bool BlockExtract;
    }

    public CoreProbeResult Probe(string path)
    {
        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            return CoreProbeResult.Failure(CoreProbeStatus.FileMissing, path);
        }

        IntPtr handle;
        try
        {
            handle = NativeLibrary.Load(path);
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or InvalidOperationException)
        {
            return CoreProbeResult.Failure(CoreProbeStatus.LoadFailed, ex.Message);
        }

        try
        {
            if (!NativeLibrary.TryGetExport(handle, "retro_api_version", out var apiPointer)
                || !NativeLibrary.TryGetExport(handle, "retro_get_system_info", out var infoPointer))
            {
                return CoreProbeResult.Failure(CoreProbeStatus.NotALibretroCore, "retro_api_version / retro_get_system_info missing");
            }

            var apiVersion = (int)Marshal.GetDelegateForFunctionPointer<RetroApiVersionDelegate>(apiPointer)();

            var info = new RetroSystemInfo();
            Marshal.GetDelegateForFunctionPointer<RetroGetSystemInfoDelegate>(infoPointer)(ref info);

            var result = new CoreProbeResult(
                apiVersion == SupportedApiVersion ? CoreProbeStatus.Verified : CoreProbeStatus.UnsupportedApiVersion,
                apiVersion,
                ReadString(info.LibraryName),
                ReadString(info.LibraryVersion),
                ReadString(info.ValidExtensions),
                info.NeedFullpath,
                info.BlockExtract,
                apiVersion == SupportedApiVersion ? null : $"api version {apiVersion}");

            return result;
        }
        finally
        {
            NativeLibrary.Free(handle);
        }
    }

    private static string ReadString(IntPtr pointer) =>
        pointer == IntPtr.Zero ? string.Empty : Marshal.PtrToStringAnsi(pointer) ?? string.Empty;
}
