using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation;
using ZamanGames.Application.Emulation.Audio;
using ZamanGames.Application.Emulation.Input;

// Runs a real libretro core with a real ROM through the product's own session: real frames, real
// audio samples, real input reads. It is the first honest answer to "does a game run".
if (args.Length < 2)
{
    Console.Error.WriteLine("usage: RealCoreCheck <core> <rom> [frames] [frame.bmp]");
    return 2;
}

var corePath = Path.GetFullPath(args[0]);
var romPath = Path.GetFullPath(args[1]);
var frames = args.Length > 2 ? int.Parse(args[2]) : 300;
var bmpPath = args.Length > 3 ? args[3] : null;
var wavPath = args.Length > 4 ? args[4] : null;

// Hold a button for the whole run so the core has something real to read every frame.
var input = new KeyboardInputSource();
input.Press("X");
input.Press("Down");

using var audio = new AudioOutput();
// A WAV file is the only proof of sound that survives the machine that made it: a machine with no
// audio device cannot play anything, but it can still write down exactly what the core produced.
IAudioSink sink = new NullAudioSink();
// The WAV takes the core's own samples, before any device pacing: a device that is not there would
// otherwise drop almost everything and leave a fraction of a second in the file.
var wav = wavPath is null ? null : new WavReceiver(wavPath);
using var session = LibretroSession.Open(corePath, Path.GetTempPath(), "ar", input, wav ?? (IAudioReceiver)audio);

var started = session.Start(romPath);
Console.WriteLine($"loaded={started.Loaded} error={started.Error ?? "-"}");
if (!started.Loaded)
{
    return 1;
}

Console.WriteLine($"av: {session.AvInfo.BaseWidth}x{session.AvInfo.BaseHeight} " +
                  $"max {session.AvInfo.MaxWidth}x{session.AvInfo.MaxHeight} " +
                  $"fps={session.AvInfo.Fps} rate={session.AvInfo.SampleRate}");
if (wav is not null && session.AvInfo.SampleRate > 0)
{
    wav.SampleRate = (int)Math.Round(session.AvInfo.SampleRate);
}

Console.WriteLine($"pixel format: {session.PixelFormat}");
Console.WriteLine($"audio device opened: {audio.Start(sink, (int)Math.Max(1, session.AvInfo.SampleRate))}");

LibretroFrame? last = null;
// A hash per frame proves the picture changes; one pixel would prove nothing.
var distinct = new HashSet<ulong>();
session.FrameReady += frame =>
{
    last = frame;
    ulong hash = 1469598103934665603;
    foreach (var b in frame.Data)
    {
        hash = (hash ^ b) * 1099511628211;
    }

    distinct.Add(hash);
};

var watch = System.Diagnostics.Stopwatch.StartNew();
var run = session.Run(frames);
watch.Stop();

Console.WriteLine($"frames requested={run.FramesRequested} delivered={run.FramesDelivered} " +
                  $"size={run.LastFrameWidth}x{run.LastFrameHeight}");
Console.WriteLine($"audio frames={run.AudioFrames} input polls={run.InputPolls}");
Console.WriteLine($"distinct frames (FNV of the pixels)={distinct.Count} of {run.FramesDelivered}");
Console.WriteLine($"wall time={watch.ElapsedMilliseconds} ms " +
                  $"({(watch.ElapsedMilliseconds > 0 ? run.FramesDelivered * 1000.0 / watch.ElapsedMilliseconds : 0):0.0} fps)");
Console.WriteLine($"declined environment commands: {string.Join(",", session.DeclinedCommands)}");

Thread.Sleep(200);
var stats = audio.Stats;
audio.Stop();
Console.WriteLine($"audio: received={stats.FramesReceived} played={stats.FramesPlayed} " +
                  $"dropped={stats.FramesDropped} underruns={stats.Underruns} deviceRate={stats.DeviceSampleRate}");

if (wav is not null)
{
    wav.Dispose();
    Console.WriteLine($"wrote {wavPath} ({wav.FramesWritten} frames at {wav.SampleRate} Hz)");
}

if (bmpPath is not null && last is not null)
{
    var bgra = LibretroFrameConverter.ToBgra(last);
    WriteBmp(bmpPath, bgra, last.Width, last.Height);
    Console.WriteLine($"wrote {bmpPath}");
}

return run.FramesDelivered > 0 ? 0 : 1;

static void WriteBmp(string path, byte[] bgra, int width, int height)
{
    var rowSize = width * 4;
    var pixelBytes = rowSize * height;
    using var stream = File.Create(path);
    using var writer = new BinaryWriter(stream);
    writer.Write((byte)'B');
    writer.Write((byte)'M');
    writer.Write(54 + pixelBytes);
    writer.Write(0);
    writer.Write(54);
    writer.Write(40);
    writer.Write(width);
    writer.Write(height);
    writer.Write((short)1);
    writer.Write((short)32);
    writer.Write(0);
    writer.Write(pixelBytes);
    writer.Write(2835);
    writer.Write(2835);
    writer.Write(0);
    writer.Write(0);

    // BMP rows run bottom-up.
    for (var y = height - 1; y >= 0; y--)
    {
        writer.Write(bgra, y * rowSize, rowSize);
    }
}

/// <summary>
/// Writes what the core produced as a plain 16-bit stereo WAV, straight from the core's audio
/// callback. The file is evidence a person can check without our word for it: play it and hear the
/// game. A machine with no audio device cannot play anything, but it can still write down exactly
/// what the core produced.
/// </summary>
internal sealed class WavReceiver : IAudioReceiver, IDisposable
{
    private readonly string _path;
    private readonly List<short> _samples = new();

    public WavReceiver(string path) => _path = path;

    /// <summary>The rate the core reported; set by the tool once the core says it.</summary>
    public int SampleRate { get; set; } = 44100;

    public int FramesWritten => _samples.Count / 2;

    public void Push(IntPtr interleavedStereo, int frames)
    {
        var buffer = new short[frames * 2];
        Marshal.Copy(interleavedStereo, buffer, 0, buffer.Length);
        _samples.AddRange(buffer);
    }

    public void PushSample(short left, short right)
    {
        _samples.Add(left);
        _samples.Add(right);
    }

    public void Dispose()
    {
        if (_samples.Count == 0)
        {
            return;
        }

        using var writer = new BinaryWriter(File.Create(_path));
        var dataBytes = _samples.Count * 2;
        writer.Write("RIFF"u8.ToArray());
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8.ToArray());
        writer.Write("fmt "u8.ToArray());
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(SampleRate);
        writer.Write(SampleRate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8.ToArray());
        writer.Write(dataBytes);
        foreach (var sample in _samples)
        {
            writer.Write(sample);
        }
    }
}
