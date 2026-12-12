using System.IO;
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
    private const int ProcessControlFlowGuardPolicy = 2;
    private const int ProcessDynamicCodePolicy = 8;
    private const int ExceptionContinueSearch = 0;
    private const uint StatusStackBufferOverrun = 0xC0000409;

    [StructLayout(LayoutKind.Sequential)]
    private struct PolicyFlags
    {
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ExceptionPointers
    {
        public IntPtr ExceptionRecord;
        public IntPtr ContextRecord;
    }

    // EXCEPTION_RECORD carries up to 15 parameters; the fail-fast subcode is parameter 0.
    [StructLayout(LayoutKind.Sequential)]
    private struct ExceptionRecord
    {
        public uint Code;
        public uint Flags;
        public IntPtr Record;
        public IntPtr Address;
        public uint NumberParameters;
        public ulong Parameter0;
        public ulong Parameter1;
        public ulong Parameter2;
        public ulong Parameter3;
        public ulong Parameter4;
        public ulong Parameter5;
        public ulong Parameter6;
        public ulong Parameter7;
        public ulong Parameter8;
        public ulong Parameter9;
        public ulong Parameter10;
        public ulong Parameter11;
        public ulong Parameter12;
        public ulong Parameter13;
        public ulong Parameter14;
    }

    private delegate int VectoredHandler(IntPtr exceptionPointers);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool SetProcessMitigationPolicy(int policy, ref PolicyFlags info, IntPtr size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetProcessMitigationPolicy(IntPtr process, int policy, ref PolicyFlags info, IntPtr size);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetCurrentProcess();

    [DllImport("kernel32.dll")]
    private static extern IntPtr AddVectoredExceptionHandler(uint first, VectoredHandler handler);

    private static VectoredHandler? _handler;

    /// <summary>The fail-fast subcode this process died with, or null when it never saw one.</summary>
    public static uint? FailFastSubcode { get; private set; }

    /// <summary>True when the shadow stack is off for this process, which is what a JIT core needs.</summary>
    public static bool Applied { get; private set; }

    /// <summary>What happened, in words, for the log and for the screen when it is refused.</summary>
    public static string Detail { get; private set; } = "not attempted";

    /// <summary>
    /// Turns the user-mode shadow stack off for this process. Returns what happened. Called in the
    /// child process that loads a core, before any core is loaded, and never in the window's process.
    /// </summary>
    /// <summary>Cores that translate code and run it, which is what the context policy breaks.</summary>
    private static readonly string[] JitCores = { "flycast" };

    /// <summary>SetContextIpValidation, and its relaxed form, in the shadow-stack policy flags.</summary>
    private const uint SetContextIpValidation = 0x4;
    private const uint SetContextIpValidationRelaxedMode = 0x400;

    public static string RelaxForJit(string? coreId = null)
    {
        if (!OperatingSystem.IsWindows())
        {
            Detail = "not windows";
            return Detail;
        }

        try
        {
            var policy = new PolicyFlags { Flags = 0 };
            if (!SetProcessMitigationPolicy(ProcessUserShadowStackPolicy, ref policy, (IntPtr)sizeof(uint)))
            {
                var refused = Marshal.GetLastWin32Error();
                Applied = false;
                Detail = $"refused by the system (error {refused})";
                return Detail;
            }

            Applied = true;
            Detail = "user shadow stack off";

            // Turning the shadow stack off is not enough for a core that translates code and runs it:
            // the kernel still validates the instruction pointer a core sets through SetThreadContext,
            // and denies it with a fail-fast (0xC0000409, subcode 48 = FAST_FAIL_SET_CONTEXT_DENIED).
            // Relaxed enforcement is the only form of that policy the kernel accepts from a process,
            // and it is applied here - in the child process that loads the core, for the cores that
            // translate code - never to the window's process and never as a system setting.
            if (coreId is not null && JitCores.Contains(coreId.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                var relaxed = new PolicyFlags { Flags = SetContextIpValidation | SetContextIpValidationRelaxedMode };
                var relaxedOk = SetProcessMitigationPolicy(ProcessUserShadowStackPolicy, ref relaxed, (IntPtr)sizeof(uint));
                Detail += relaxedOk
                    ? "; context validation relaxed"
                    : $"; context validation refused (error {Marshal.GetLastWin32Error()})";
            }

            return Detail;
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            Applied = false;
            Detail = "no mitigation api on this Windows";
            return Detail;
        }
    }

    /// <summary>
    /// Reads the mitigations that can end a process with a fail-fast instead of an exception, and
    /// tries to lift the two a just-in-time compiler cannot live with. Read-only for anything the
    /// system refuses to change after start-up; the answer is written to the log either way, so the
    /// next run says which guard was on rather than leaving it to be guessed.
    /// </summary>
    public static string DescribeGuards()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "not windows";
        }

        var cfg = Read(ProcessControlFlowGuardPolicy, out var cfgError);
        var acg = Read(ProcessDynamicCodePolicy, out var acgError);
        var cet = Read(ProcessUserShadowStackPolicy, out var cetError);

        var parts = new List<string>
        {
            $"cfg={Describe(cfg, cfgError)}",
            $"dynamicCode={Describe(acg, acgError)}",
            $"shadowStack={Describe(cet, cetError)}",
        };

        if (cfg is { } cfgFlags && (cfgFlags & 1) != 0)
        {
            var lifted = new PolicyFlags { Flags = cfgFlags & ~1u };
            var ok = SetProcessMitigationPolicy(ProcessControlFlowGuardPolicy, ref lifted, (IntPtr)sizeof(uint));
            parts.Add(ok
                ? "cfgLifted=True"
                : $"cfgLifted=False error={Marshal.GetLastWin32Error()}");
        }

        return string.Join(' ', parts);
    }

    private static uint? Read(int policy, out int error)
    {
        var flags = new PolicyFlags();
        if (GetProcessMitigationPolicy(GetCurrentProcess(), policy, ref flags, (IntPtr)sizeof(uint)))
        {
            error = 0;
            return flags.Flags;
        }

        error = Marshal.GetLastWin32Error();
        return null;
    }

    private static string Describe(uint? flags, int error) =>
        flags is { } value ? $"0x{value:x}" : $"error{error}";

    /// <summary>
    /// Watches for the fail-fast that ends a core, and writes its subcode to stderr before the
    /// process goes. A fail-fast is not an exception anything can recover from, so the only thing
    /// worth doing is naming it: 10 is a control-flow-guard rejection of an indirect call, which is
    /// what generated code hits, and 5 is a bad argument.
    /// </summary>
    public static void WatchForFailFast()
    {
        if (!OperatingSystem.IsWindows() || _handler is not null)
        {
            return;
        }

        _handler = info =>
        {
            try
            {
                var pointers = Marshal.PtrToStructure<ExceptionPointers>(info);
                var record = Marshal.PtrToStructure<ExceptionRecord>(pointers.ExceptionRecord);
                if (record.Code == StatusStackBufferOverrun)
                {
                    FailFastSubcode = (uint)record.Parameter0;
                    var line = $"fail-fast subcode={record.Parameter0} parameters={record.NumberParameters} address=0x{record.Address.ToInt64():x}";
                    Console.Error.WriteLine(line);
                    Console.Error.Flush();
                    // stderr is not readable without a token from CI, so the same line goes to a
                    // file the workflow can read and publish as an annotation.
                    try
                    {
                        var folder = Path.Combine(AppPaths.DataRoot, "logs");
                        Directory.CreateDirectory(folder);
                        File.AppendAllText(Path.Combine(folder, "fail-fast.txt"), line + Environment.NewLine);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // The line is already on stderr; losing the copy must not change the fault.
                    }
                }
            }
            catch (Exception ex) when (ex is ArgumentException or AccessViolationException)
            {
                // Nothing useful left to say if even the record cannot be read.
            }

            return ExceptionContinueSearch;
        };

        AddVectoredExceptionHandler(1, _handler);
    }
}
