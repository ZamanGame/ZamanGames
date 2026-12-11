namespace ZamanGames.Application.Emulation;

/// <summary>
/// A synthetic frame used only to prove the drawing path end to end: eight colour bars in RGB565,
/// which a converter can turn into pixels and a bitmap can show. It is not a game, not a core and
/// nothing in the product claims otherwise.
/// </summary>
public static class LibretroTestPattern
{
    /// <summary>Colour bars, left to right: white, yellow, cyan, green, magenta, red, blue, black.</summary>
    private static readonly ushort[] Bars565 =
    {
        0xFFFF, 0xFFE0, 0x07FF, 0x07E0, 0xF81F, 0xF800, 0x001F, 0x0000,
    };

    public static LibretroFrame Rgb565Bars(int width = 320, int height = 240)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        var pitch = width * 2;
        var data = new byte[pitch * height];
        var barWidth = Math.Max(1, width / Bars565.Length);

        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var bar = Math.Min(x / barWidth, Bars565.Length - 1);
                var value = Bars565[bar];

                // The bottom eighth is a grey ramp, so a scaled or squashed frame is obvious.
                if (y >= height - (height / 8))
                {
                    var level = (byte)(255 * x / Math.Max(1, width - 1));
                    var grey = (ushort)(((level >> 3) << 11) | ((level >> 2) << 5) | (level >> 3));
                    value = grey;
                }

                var index = (y * pitch) + (x * 2);
                data[index] = (byte)(value & 0xFF);
                data[index + 1] = (byte)(value >> 8);
            }
        }

        return new LibretroFrame(data, width, height, pitch, LibretroPixelFormat.Rgb565);
    }
}
