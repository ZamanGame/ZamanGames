using ZamanGames.Application.Emulation.Audio;

namespace ZamanGames.Tests;

public sealed class AudioPipelineTests
{
    [Fact]
    public void Frames_written_to_the_ring_come_back_in_order()
    {
        var ring = new AudioRingBuffer(8);
        var input = new short[] { 1, 2, 3, 4, 5, 6 };
        var output = new short[6];

        Assert.Equal(3, ring.Write(input, 3));
        Assert.Equal(3, ring.Available);
        Assert.Equal(3, ring.Read(output, 3));

        Assert.Equal(new short[] { 1, 2, 3, 4, 5, 6 }, output);
        Assert.Equal(0, ring.Available);
    }

    [Fact]
    public void A_full_ring_drops_what_it_cannot_take_and_counts_it()
    {
        var ring = new AudioRingBuffer(2);
        var input = new short[8];

        Assert.Equal(2, ring.Write(input, 4));
        Assert.Equal(2, ring.DroppedFrames);
        Assert.Equal(0, ring.Write(input, 1));
        Assert.Equal(3, ring.DroppedFrames);
    }

    [Fact]
    public void The_ring_wraps_around_without_losing_order()
    {
        var ring = new AudioRingBuffer(4);
        var output = new short[8];

        ring.Write(new short[] { 1, 2, 3, 4, 5, 6 }, 3);
        ring.Read(output, 2);
        ring.Write(new short[] { 7, 8, 9, 10 }, 2);
        var read = ring.Read(output, 4);

        Assert.Equal(3, read);
        Assert.Equal(new short[] { 5, 6, 7, 8, 9, 10 }, output[..6]);
    }

    [Fact]
    public void Clearing_the_ring_leaves_nothing_to_read()
    {
        var ring = new AudioRingBuffer(4);
        ring.Write(new short[] { 1, 2, 3, 4 }, 2);
        ring.Clear();

        Assert.Equal(0, ring.Available);
        Assert.Equal(0, ring.Read(new short[4], 2));
    }

    [Fact]
    public void At_the_same_rate_the_resampler_passes_samples_through()
    {
        var resampler = new StreamingResampler(48000, 48000);
        var output = new short[8];

        var written = resampler.Resample(new short[] { 10, 20, 30, 40, 50, 60 }, 3, output);

        Assert.True(resampler.IsPassThrough);
        Assert.Equal(3, written);
        Assert.Equal(new short[] { 10, 20, 30, 40, 50, 60 }, output[..6]);
    }

    [Fact]
    public void Halving_the_rate_produces_about_half_the_frames()
    {
        var resampler = new StreamingResampler(48000, 24000);
        var input = new short[100 * 2];
        var output = new short[resampler.MaxOutputFrames(100) * 2];

        var written = resampler.Resample(input, 100, output);

        Assert.InRange(written, 48, 51);
    }

    [Fact]
    public void Raising_the_rate_produces_about_the_expected_frames_and_keeps_the_level()
    {
        var resampler = new StreamingResampler(44100, 48000);
        var input = new short[441 * 2];
        for (var i = 0; i < input.Length; i++)
        {
            input[i] = 1000;
        }

        var output = new short[resampler.MaxOutputFrames(441) * 2];
        var written = resampler.Resample(input, 441, output);

        Assert.InRange(written, 478, 482);
        for (var i = 0; i < written * 2; i++)
        {
            Assert.Equal(1000, output[i]);
        }
    }

    [Fact]
    public void A_rate_change_carries_the_last_frame_across_a_batch_boundary()
    {
        var resampler = new StreamingResampler(44100, 48000);
        var output = new short[resampler.MaxOutputFrames(64) * 2];
        var input = new short[64 * 2];
        for (var i = 0; i < input.Length; i++)
        {
            input[i] = 500;
        }

        resampler.Resample(input, 64, output);
        var second = resampler.Resample(input, 64, output);

        // The second batch is not empty: the carried frame seeds it instead of starting silent.
        Assert.True(second > 60);
        for (var i = 0; i < second * 2; i++)
        {
            Assert.Equal(500, output[i]);
        }
    }

    [Fact]
    public void An_output_plays_what_a_core_pushes_through_a_null_device()
    {
        using var output = new AudioOutput();
        using var sink = new NullAudioSink();

        Assert.True(output.Start(sink, 48000));

        var chunk = new short[480 * 2];
        for (var i = 0; i < 20; i++)
        {
            output.Push(chunk, 480);
            Thread.Sleep(10);
        }

        Thread.Sleep(120);
        var stats = output.Stats;
        output.Stop();

        Assert.True(stats.DeviceOpen);
        Assert.Equal(9600, stats.FramesReceived);
        Assert.True(stats.FramesPlayed > 8000, $"played {stats.FramesPlayed} of {stats.FramesReceived}");
        Assert.True(stats.IsAudible);
    }

    [Fact]
    public void An_output_resamples_to_the_rate_the_device_accepted()
    {
        using var output = new AudioOutput();
        using var sink = new FixedRateSink(48000);

        Assert.True(output.Start(sink, 44100));

        var chunk = new short[441 * 2];
        for (var i = 0; i < 20; i++)
        {
            output.Push(chunk, 441);
            Thread.Sleep(10);
        }

        Thread.Sleep(150);
        var stats = output.Stats;
        output.Stop();

        Assert.Equal(44100, stats.CoreSampleRate);
        Assert.Equal(48000, stats.DeviceSampleRate);
        Assert.True(stats.FramesPlayed > stats.FramesReceived, $"played {stats.FramesPlayed} for {stats.FramesReceived} received");
    }

    [Fact]
    public void A_device_that_refuses_to_open_is_reported_and_does_not_run()
    {
        using var output = new AudioOutput();
        using var sink = new RefusingSink();

        Assert.False(output.Start(sink, 44100));

        var stats = output.Stats;
        Assert.False(stats.DeviceOpen);
        Assert.False(stats.IsAudible);
        Assert.False(output.IsRunning);
        Assert.Contains("no device", stats.Error, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_device_probe_reports_no_probe_rather_than_a_pass_when_there_is_no_factory()
    {
        var status = AudioDeviceProbe.Probe(null);

        Assert.False(status.Probed);
        Assert.False(status.Opened);
    }

    [Fact]
    public void The_device_probe_reports_the_rate_the_device_accepted()
    {
        var status = AudioDeviceProbe.Probe(new FixedRateSinkFactory(48000), 44100);

        Assert.True(status.Probed);
        Assert.True(status.Opened);
        Assert.Equal(48000, status.SampleRate);
        Assert.Null(status.Error);
    }

    [Fact]
    public void The_device_probe_reports_a_refusal_with_its_reason()
    {
        var status = AudioDeviceProbe.Probe(new RefusingSinkFactory());

        Assert.True(status.Probed);
        Assert.False(status.Opened);
        Assert.Contains("no device", status.Error, StringComparison.OrdinalIgnoreCase);
    }

    private sealed class FixedRateSink : IAudioSink
    {
        private long _played;

        public FixedRateSink(int rate) => SampleRate = rate;

        public bool IsOpen { get; private set; }

        public int SampleRate { get; }

        public string? LastError => null;

        public long FramesPlayed => Interlocked.Read(ref _played);

        public bool Open(int sampleRate)
        {
            IsOpen = true;
            return true;
        }

        public int Write(ReadOnlySpan<short> interleavedStereo, int frames)
        {
            Interlocked.Add(ref _played, frames);
            return frames;
        }

        public void Dispose() => IsOpen = false;
    }

    private sealed class RefusingSink : IAudioSink
    {
        public bool IsOpen => false;

        public int SampleRate => 0;

        public string? LastError => "no device available";

        public long FramesPlayed => 0;

        public bool Open(int sampleRate) => false;

        public int Write(ReadOnlySpan<short> interleavedStereo, int frames) => 0;

        public void Dispose()
        {
        }
    }

    private sealed class FixedRateSinkFactory : IAudioSinkFactory
    {
        private readonly int _rate;

        public FixedRateSinkFactory(int rate) => _rate = rate;

        public IAudioSink Create(int sampleRate) => new FixedRateSink(_rate);
    }

    private sealed class RefusingSinkFactory : IAudioSinkFactory
    {
        public IAudioSink Create(int sampleRate) => new RefusingSink();
    }
}

/// <summary>
/// The two ways sound can be missing are different facts, and the screen says them differently.
/// These tests pin the contract the sink and the screen share.
/// </summary>
public sealed class AudioFailureMessageTests
{
    [Fact]
    public void A_machine_with_no_device_is_recognised_as_such()
    {
        Assert.True(AudioFailureMessage.IsNoDevice(AudioFailureMessage.NoDevice));
    }

    [Fact]
    public void A_device_that_refused_to_open_is_not_reported_as_a_missing_device()
    {
        Assert.False(AudioFailureMessage.IsNoDevice("waveOut 2"));
        Assert.False(AudioFailureMessage.IsNoDevice(null));
        Assert.False(AudioFailureMessage.IsNoDevice(""));
    }
}
