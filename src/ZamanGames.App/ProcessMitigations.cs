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

    /// <summary>True when the shadow stack is off for this process, which is what a JIT core needs.</summary>
    public static bool Applied { get; private set; }

    /// <summary>What happened, in words, for the log and for the screen when it is refused.</summary>
    public static string Detail { get; private set; } = "not attempted";

    /// <summary>
    /// Turns the user-mode shadow stack off for this process. Returns what happened. Called in the
    /// child process that loads a core, before any core is loaded, and never in the window's process.
    /// </summary>
    public static string RelaxForJit()
    {
        if (!OperatingSystem.IsWindows())
        {
            Detail = "not windows";
            return Detail;
        }

        try
        {
            var policy = new ShadowStackPolicy { Flags = 0 };
            if (SetProcessMitigationPolicy(ProcessUserShadowStackPolicy, ref policy, (IntPtr)sizeof(uint)))
            {
                Applied = true;
                Detail = "user shadow stack off";
                return Detail;
            }

            var error = Marshal.GetLastWin32Error();
            Applied = false;
            Detail = $"refused by the system (error {error})";
            return Detail;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            Applied = false;
            Detail = "no mitigation api on this Windows";
            return Detail;
        }
    }
}
