using ZamanGames.Application.Emulation;

namespace ZamanGames.Tests;

public sealed class LibretroFrameTests
{
    [Fact]
    public void Rgb565_red_becomes_bgra_with_full_alpha()
    {
        // 0xF800 is pure red in RGB565.
        var frame = new LibretroFrame(new byte[] { 0x00, 0xF8 }, 1, 1, 2, LibretroPixelFormat.Rgb565);

        var bgra = LibretroFrameConverter.ToBgra(frame);

        Assert.Equal(new byte[] { 0, 0, 255, 255 }, bgra);
    }

    [Fact]
    public void Rgb565_green_and_blue_land_in_the_right_channels()
    {
        var green = LibretroFrameConverter.ToBgra(
            new LibretroFrame(new byte[] { 0xE0, 0x07 }, 1, 1, 2, LibretroPixelFormat.Rgb565)); // 0x07E0
        var blue = LibretroFrameConverter.ToBgra(
            new LibretroFrame(new byte[] { 0x1F, 0x00 }, 1, 1, 2, LibretroPixelFormat.Rgb565)); // 0x001F

        Assert.Equal(0, green[0]);
        Assert.Equal(255, green[1]);
        Assert.Equal(0, green[2]);
        Assert.Equal(255, green[3]);

        Assert.Equal(255, blue[0]);
        Assert.Equal(0, blue[1]);
        Assert.Equal(0, blue[2]);
    }

    [Fact]
    public void Zero_rgb1555_white_comes_out_white()
    {
        // 0x7FFF is white in 0RGB1555.
        var bgra = LibretroFrameConverter.ToBgra(
            new LibretroFrame(new byte[] { 0xFF, 0x7F }, 1, 1, 2, LibretroPixelFormat.Rgb1555));

        Assert.Equal(new byte[] { 255, 255, 255, 255 }, bgra);
    }

    [Fact]
    public void Xrgb8888_keeps_its_channels_in_order()
    {
        var bgra = LibretroFrameConverter.ToBgra(
            new LibretroFrame(new byte[] { 10, 20, 30, 0 }, 1, 1, 4, LibretroPixelFormat.Xrgb8888));

        Assert.Equal(new byte[] { 10, 20, 30, 255 }, bgra);
    }

    [Fact]
    public void A_pitch_wider_than_the_frame_is_skipped_not_drawn()
    {
        // Two rows of two pixels, but each row carries four pixels of pitch.
        var data = new byte[]
        {
            0x00, 0xF8, 0x00, 0xF8, 0xFF, 0xFF, 0xFF, 0xFF,
            0x1F, 0x00, 0x1F, 0x00, 0xFF, 0xFF, 0xFF, 0xFF,
        };

        var bgra = LibretroFrameConverter.ToBgra(new LibretroFrame(data, 2, 2, 8, LibretroPixelFormat.Rgb565));

        Assert.Equal(2 * 2 * 4, bgra.Length);
        // First row: two red pixels.
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, bgra[0..4]);
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, bgra[4..8]);
        // Second row: two blue pixels, taken from the start of the second row, not from the padding.
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, bgra[8..12]);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, bgra[12..16]);
    }

    [Fact]
    public void A_short_frame_is_drawn_as_far_as_it_goes_instead_of_throwing()
    {
        var frame = new LibretroFrame(new byte[] { 0x00, 0xF8 }, 4, 4, 8, LibretroPixelFormat.Rgb565);

        var bgra = LibretroFrameConverter.ToBgra(frame);

        Assert.Equal(4 * 4 * 4, bgra.Length);
        Assert.Equal(new byte[] { 0, 0, 255, 255 }, bgra[0..4]);
    }

    [Fact]
    public void An_empty_frame_comes_back_fully_transparent_and_sized()
    {
        var bgra = LibretroFrameConverter.ToBgra(
            new LibretroFrame(Array.Empty<byte>(), 2, 2, 0, LibretroPixelFormat.Rgb565));

        Assert.Equal(16, bgra.Length);
        Assert.All(bgra, b => Assert.Equal(0, b));
    }
}
