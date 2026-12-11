namespace ZamanGames.Application.Emulation;

/// <summary>One frame exactly as the core handed it over, before any conversion.</summary>
public sealed record LibretroFrame(
    byte[] Data,
    int Width,
    int Height,
    int Pitch,
    LibretroPixelFormat Format);

/// <summary>
/// Turns a core's frame into 32-bit BGRA, which is what a WPF bitmap wants. Kept as pure
/// functions so the colour maths is tested without a window, a core or a graphics device.
/// </summary>
public static class LibretroFrameConverter
{
    public const int BytesPerOutputPixel = 4;

    /// <summary>Output buffer size for a frame of this size.</summary>
    public static int OutputLength(int width, int height) => width * height * BytesPerOutputPixel;

    /// <summary>
    /// Converts one frame to BGRA. Rows are read using the core's own pitch, which can be wider
    /// than the visible width, and the padding is skipped instead of being drawn as pixels.
    /// </summary>
    public static byte[] ToBgra(LibretroFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        var width = frame.Width;
        var height = frame.Height;
        var source = frame.Data;
        var output = new byte[OutputLength(width, height)];

        if (width <= 0 || height <= 0 || source.Length == 0)
        {
            return output;
        }

        var bytesPerSourcePixel = frame.Format == LibretroPixelFormat.Xrgb8888 ? 4 : 2;
        var pitch = frame.Pitch > 0 ? frame.Pitch : width * bytesPerSourcePixel;

        for (var y = 0; y < height; y++)
        {
            var rowStart = y * pitch;
            var outputRow = y * width * BytesPerOutputPixel;

            for (var x = 0; x < width; x++)
            {
                var sourceIndex = rowStart + (x * bytesPerSourcePixel);
                var targetIndex = outputRow + (x * BytesPerOutputPixel);

                if (sourceIndex + bytesPerSourcePixel > source.Length)
                {
                    // A short frame is drawn as far as it goes instead of throwing inside a frame.
                    return output;
                }

                switch (frame.Format)
                {
                    case LibretroPixelFormat.Xrgb8888:
                        // Memory order on a little-endian machine is B, G, R, X.
                        output[targetIndex] = source[sourceIndex];
                        output[targetIndex + 1] = source[sourceIndex + 1];
                        output[targetIndex + 2] = source[sourceIndex + 2];
                        output[targetIndex + 3] = 255;
                        break;

                    case LibretroPixelFormat.Rgb565:
                    {
                        var value = (ushort)(source[sourceIndex] | (source[sourceIndex + 1] << 8));
                        var r = (value >> 11) & 0x1F;
                        var g = (value >> 5) & 0x3F;
                        var b = value & 0x1F;
                        output[targetIndex] = (byte)((b << 3) | (b >> 2));
                        output[targetIndex + 1] = (byte)((g << 2) | (g >> 4));
                        output[targetIndex + 2] = (byte)((r << 3) | (r >> 2));
                        output[targetIndex + 3] = 255;
                        break;
                    }

                    default:
                    {
                        var value = (ushort)(source[sourceIndex] | (source[sourceIndex + 1] << 8));
                        var r = (value >> 10) & 0x1F;
                        var g = (value >> 5) & 0x1F;
                        var b = value & 0x1F;
                        output[targetIndex] = (byte)((b << 3) | (b >> 2));
                        output[targetIndex + 1] = (byte)((g << 3) | (g >> 2));
                        output[targetIndex + 2] = (byte)((r << 3) | (r >> 2));
                        output[targetIndex + 3] = 255;
                        break;
                    }
                }
            }
        }

        return output;
    }
}
