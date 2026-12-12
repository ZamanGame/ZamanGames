using System.Runtime.InteropServices;

namespace ZamanGames.App;

/// <summary>
/// Windows security mitigations that a JIT cannot live with. Flycast translates SH-4 code into
/// machine code and runs it, and a process that is checking every indirect branch against a shadow
/// stack kills that generated code with 0xC0000409 - a fail-fast, not a managed exception, which is
/// exactly the shape the Dreamcast runs die with on the Windows runner and never under Wine.
/// The mitigation is switched off for this process only, before any core is loaded.
/// </summary>
internal static class ProcessMitigations
{
    private const int ProcessUserShadowStackPolicy = 13;

    [StructLayout(LayoutKind.Sequential)]
    private struct ShadowStackPolicy
    {
        public uint Flags;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessMitigationPolicy(int policy, ref ShadowStackPolicy info, IntPtr size);

    /// <summary>Turns the user-mode shadow stack off for this process. Returns what happened, for the log.</summary>
    public static string RelaxForJit()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "not windows";
        }

        try
        {
            var policy = new ShadowStackPolicy { Flags = 0 };
            var ok = SetProcessMitigationPolicy(ProcessUserShadowStackPolicy, ref policy, (IntPtr)sizeof(uint));
            return ok
                ? "user shadow stack off"
                : $"user shadow stack unchanged (error {Marshal.GetLastWin32Error()})";
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return "no mitigation api";
        }
    }
}
