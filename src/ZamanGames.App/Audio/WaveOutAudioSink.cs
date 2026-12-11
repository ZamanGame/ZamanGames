using System.Runtime.InteropServices;
using ZamanGames.Application.Emulation.Audio;

namespace ZamanGames.App.Audio;

/// <summary>
/// Plays samples through the Windows waveOut API, which needs no third-party library and no
/// exclusive-mode negotiation: a small ring of prepared buffers is kept in the driver, and each
/// write waits for a free one. Every failure is returned as a message from the system, so the app
/// can say why there is no sound instead of pretending there is.
/// </summary>
public sealed class WaveOutAudioSink : IAudioSink
{
    private const int BufferCount = 4;
    private const int BufferFrames = 1024;
    private const int Channels = 2;
    private const int BitsPerSample = 16;
    private const uint WaveMapper = uint.MaxValue;
    private const uint HeaderDone = 0x00000001;
    private const uint HeaderPrepared = 0x00000002;
    private const ushort FormatPcm = 1;

    private readonly object _gate = new();
    private readonly IntPtr[] _headers = new IntPtr[BufferCount];
    private readonly IntPtr[] _buffers = new IntPtr[BufferCount];
    private readonly short[] _copy = new short[BufferFrames * Channels];

    private IntPtr _handle = IntPtr.Zero;
    private int _next;
    private long _framesPlayed;
    private string? _lastError;
    private bool _disposed;

    public bool IsOpen => _handle != IntPtr.Zero;

    public int SampleRate { get; private set; }

    public string? LastError => _lastError;

    /// <summary>How many waveOut devices Windows reports. Zero means there is no sound card.</summary>
    public int DeviceCount { get; private set; }

    public long FramesPlayed => Interlocked.Read(ref _framesPlayed);

    /// <summary>
    /// Opens the device at the requested rate, and if the device refuses that rate falls back to
    /// 48 kHz and then 44.1 kHz. A rate change is not a failure: the audio path resamples to
    /// whatever the device accepted.
    /// </summary>
    public bool Open(int sampleRate)
    {
        lock (_gate)
        {
            if (IsOpen)
            {
                return true;
            }

            foreach (var rate in new[] { sampleRate, 48000, 44100 }.Distinct())
            {
                if (TryOpen(rate))
                {
                    return true;
                }
            }

            return false;
        }
    }

    public int Write(ReadOnlySpan<short> interleavedStereo, int frames)
    {
        if (frames <= 0 || !IsOpen)
        {
            return 0;
        }

        var offset = 0;
        while (offset < frames)
        {
            var chunk = Math.Min(frames - offset, BufferFrames);
            if (!WriteChunk(interleavedStereo.Slice(offset * Channels, chunk * Channels), chunk))
            {
                return offset;
            }

            offset += chunk;
        }

        Interlocked.Add(ref _framesPlayed, frames);
        return frames;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        lock (_gate)
        {
            if (!IsOpen)
            {
                return;
            }

            waveOutReset(_handle);
            for (var i = 0; i < BufferCount; i++)
            {
                if (_headers[i] != IntPtr.Zero)
                {
                    waveOutUnprepareHeader(_handle, _headers[i], Marshal.SizeOf<WaveHeader>());
                    Marshal.FreeHGlobal(_headers[i]);
                    _headers[i] = IntPtr.Zero;
                }

                if (_buffers[i] != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_buffers[i]);
                    _buffers[i] = IntPtr.Zero;
                }
            }

            waveOutClose(_handle);
            _handle = IntPtr.Zero;
        }
    }

    private bool TryOpen(int sampleRate)
    {
        var format = new WaveFormat
        {
            FormatTag = FormatPcm,
            Channels = Channels,
            SamplesPerSecond = (uint)sampleRate,
            BitsPerSample = BitsPerSample,
            BlockAlign = Channels * BitsPerSample / 8,
            AverageBytesPerSecond = (uint)(sampleRate * Channels * BitsPerSample / 8),
            ExtraSize = 0,
        };

        // Counted before opening: "there is no sound card" and "the card refused" are different
        // facts, and a screen that shows the same line for both tells the user nothing.
        DeviceCount = waveOutGetNumDevs();

        var result = waveOutOpen(out var handle, WaveMapper, ref format, IntPtr.Zero, IntPtr.Zero, 0);
        if (result != 0)
        {
            _lastError = DeviceCount == 0
                ? ZamanGames.Application.Emulation.Audio.AudioFailureMessage.NoDevice
                : Describe(result);
            return false;
        }

        _handle = handle;
        SampleRate = sampleRate;

        for (var i = 0; i < BufferCount; i++)
        {
            _buffers[i] = Marshal.AllocHGlobal(BufferFrames * Channels * sizeof(short));
            _headers[i] = Marshal.AllocHGlobal(Marshal.SizeOf<WaveHeader>());
            var header = new WaveHeader
            {
                Data = _buffers[i],
                BufferLength = (uint)(BufferFrames * Channels * sizeof(short)),
            };

            Marshal.StructureToPtr(header, _headers[i], false);
            var prepare = waveOutPrepareHeader(_handle, _headers[i], Marshal.SizeOf<WaveHeader>());
            if (prepare != 0)
            {
                _lastError = Describe(prepare);
                Dispose();
                return false;
            }
        }

        return true;
    }

    private bool WriteChunk(ReadOnlySpan<short> samples, int frames)
    {
        var index = _next;
        _next = (_next + 1) % BufferCount;

        var header = Marshal.PtrToStructure<WaveHeader>(_headers[index]);
        var waited = 0;
        while ((header.Flags & HeaderDone) == 0 && waited < 500)
        {
            Thread.Sleep(1);
            waited++;
            header = Marshal.PtrToStructure<WaveHeader>(_headers[index]);
        }

        if ((header.Flags & HeaderDone) == 0 && waited >= 500)
        {
            _lastError = "the audio device did not take a buffer within 500 ms";
            return false;
        }

        samples.CopyTo(_copy);
        Marshal.Copy(_copy, 0, _buffers[index], samples.Length);

        header.BufferLength = (uint)(frames * Channels * sizeof(short));
        header.Flags = HeaderPrepared;
        Marshal.StructureToPtr(header, _headers[index], false);

        var write = waveOutWrite(_handle, _headers[index], Marshal.SizeOf<WaveHeader>());
        if (write != 0)
        {
            _lastError = Describe(write);
            return false;
        }

        return true;
    }

    /// <summary>
    /// A short, language-neutral reason for a failed open. The system's own sentence is a whole
    /// English line, and it would be dropped into the middle of an Arabic diagnostic line on screen;
    /// the code carries the same information and reads the same in either language.
    /// </summary>
    private static string Describe(int code) => $"waveOut {code}";

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormat
    {
        public ushort FormatTag;
        public ushort Channels;
        public uint SamplesPerSecond;
        public uint AverageBytesPerSecond;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort ExtraSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHeader
    {
        public IntPtr Data;
        public uint BufferLength;
        public uint BytesRecorded;
        public IntPtr User;
        public uint Flags;
        public uint Loops;
        public IntPtr Next;
        public IntPtr Reserved;
    }

    [DllImport("winmm.dll", EntryPoint = "waveOutGetNumDevs")]
    private static extern int waveOutGetNumDevs();

    [DllImport("winmm.dll", EntryPoint = "waveOutOpen")]
    private static extern int waveOutOpen(out IntPtr handle, uint deviceId, ref WaveFormat format, IntPtr callback, IntPtr instance, uint flags);

    [DllImport("winmm.dll", EntryPoint = "waveOutPrepareHeader")]
    private static extern int waveOutPrepareHeader(IntPtr handle, IntPtr header, int headerSize);

    [DllImport("winmm.dll", EntryPoint = "waveOutUnprepareHeader")]
    private static extern int waveOutUnprepareHeader(IntPtr handle, IntPtr header, int headerSize);

    [DllImport("winmm.dll", EntryPoint = "waveOutWrite")]
    private static extern int waveOutWrite(IntPtr handle, IntPtr header, int headerSize);

    [DllImport("winmm.dll", EntryPoint = "waveOutReset")]
    private static extern int waveOutReset(IntPtr handle);

    [DllImport("winmm.dll", EntryPoint = "waveOutClose")]
    private static extern int waveOutClose(IntPtr handle);
}

/// <summary>Hands out waveOut sinks at a requested rate.</summary>
public sealed class WaveOutAudioSinkFactory : IAudioSinkFactory
{
    public IAudioSink Create(int sampleRate) => new WaveOutAudioSink();
}
