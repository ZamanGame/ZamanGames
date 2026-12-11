using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

public sealed class LibretroTestPatternTests
{
    [Fact]
    public void The_pattern_has_the_requested_size_and_pitch()
    {
        var frame = LibretroTestPattern.Rgb565Bars(320, 240);

        Assert.Equal(320, frame.Width);
        Assert.Equal(240, frame.Height);
        Assert.Equal(640, frame.Pitch);
        Assert.Equal(640 * 240, frame.Data.Length);
        Assert.Equal(LibretroPixelFormat.Rgb565, frame.Format);
    }

    [Fact]
    public void The_first_bar_is_white_and_the_last_bar_is_black()
    {
        var frame = LibretroTestPattern.Rgb565Bars(320, 240);

        var left = LibretroFrameConverter.ToBgra(frame)[0..4];
        var lastBarStart = (320 / 8 * 7) * 4;
        var right = LibretroFrameConverter.ToBgra(frame)[lastBarStart..(lastBarStart + 4)];

        Assert.Equal(new byte[] { 255, 255, 255, 255 }, left);
        Assert.Equal(new byte[] { 0, 0, 0, 255 }, right);
    }

    [Fact]
    public void The_bottom_ramp_gets_lighter_from_left_to_right()
    {
        var frame = LibretroTestPattern.Rgb565Bars(320, 240);
        var bgra = LibretroFrameConverter.ToBgra(frame);
        var row = (240 - 1) * 320 * 4;

        var firstPixel = bgra[row];
        var lastPixel = bgra[row + ((320 - 1) * 4)];

        Assert.True(lastPixel > firstPixel, $"expected the ramp to brighten: {firstPixel} -> {lastPixel}");
    }
}
