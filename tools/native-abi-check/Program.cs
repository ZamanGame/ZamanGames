using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;

// Drives a compiled fake libretro core through the real frontend callbacks and compares what the
// core recorded with what the frontend was told to report. It proves the native ABI of the input,
// audio and timing paths; it proves nothing about any real emulator.
if (args.Length < 1)
{
    Console.Error.WriteLine("usage: NativeAbiCheck <fake-core.so>");
    return 2;
}

var corePath = Path.GetFullPath(args[0]);
var gamePath = Path.Combine(Path.GetTempPath(), $"zaman-abi-{Guid.NewGuid():N}.fake");
File.WriteAllBytes(gamePath, new byte[] { 0x5A, 0x41, 0x4D });

var failures = 0;
void Check(string name, object? actual, object? expected)
{
    var ok = Equals(actual?.ToString(), expected?.ToString());
    if (!ok)
    {
        failures++;
    }

    Console.WriteLine($"{(ok ? "PASS" : "FAIL"),-4}  {name,-34} actual={actual} expected={expected}");
}

var keyboard = new KeyboardInputSource();
keyboard.Press("X");   // A
keyboard.Press("Up");  // Up
var expectedBits = (1 << (int)RetroJoypadId.A) | (1 << (int)RetroJoypadId.Up);

using var audio = new AudioOutput();
using var sink = new NullAudioSink();

using var session = LibretroSession.Open(corePath, Path.GetTempPath(), "ar", keyboard, audio);
var started = session.Start(gamePath);
Check("core loaded the game", started.Loaded, true);
Check("reported fps", Math.Round(session.AvInfo.Fps, 4), 59.7275);
Check("reported sample rate", session.AvInfo.SampleRate, 32768);
Check("reported base size", $"{session.AvInfo.BaseWidth}x{session.AvInfo.BaseHeight}", "240x160");

Check("audio device opened", audio.Start(sink, (int)session.AvInfo.SampleRate), true);

var run = session.Run(3);
Check("frames delivered", run.FramesDelivered, 3);
Check("last frame size", $"{run.LastFrameWidth}x{run.LastFrameHeight}", "4x2");
Check("input polls", run.InputPolls, 3);

// The same library is already loaded by the session, so these getters read the core's own globals.
var core = NativeLibrary.Load(corePath);
uint Get(string name) =>
    (uint)(Marshal.GetDelegateForFunctionPointer<Getter>(NativeLibrary.GetExport(core, name)))();

Check("buttons read one by one", Get("fakecore_buttons_from_ids"), (uint)expectedBits);
Check("buttons read as one mask", Get("fakecore_buttons_from_mask"), (uint)expectedBits);
Check("frontend offered bitmasks", Get("fakecore_supports_bitmasks"), 1u);
Check("core ran its frames", Get("fakecore_frames"), 3u);
Check("audio frames through the batch callback", Get("fakecore_audio_frames"), 3u * 735u);
Check("audio frames through the single callback", Get("fakecore_audio_single_calls"), 3u);

// Release both keys: the next frame must see nothing, or a stuck button would show up here.
keyboard.ReleaseAll();
session.Run(1);
Check("buttons after release", Get("fakecore_buttons_from_ids"), 0u);

Thread.Sleep(250);
var stats = audio.Stats;
audio.Stop();
// Four frames ran: three with both keys held and one after the release. Each frame produced 735
// frames through the batch callback plus one through the single-sample callback.
Check("audio frames received", stats.FramesReceived, (4L * 735) + 4);
Check("audio frames played above zero", stats.FramesPlayed > 0, true);
Check("audio device rate", stats.DeviceSampleRate, 32768);
Check("audio device open", stats.DeviceOpen, true);

Console.WriteLine();
NativeLibrary.Free(core);
Console.WriteLine(failures == 0 ? "RESULT: all native ABI checks passed" : $"RESULT: {failures} check(s) failed");
return failures == 0 ? 0 : 1;

[UnmanagedFunctionPointer(CallingConvention.Cdecl)]
internal delegate uint Getter();
