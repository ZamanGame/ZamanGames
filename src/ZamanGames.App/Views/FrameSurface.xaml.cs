using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ZamanGames.Application.Emulation;

namespace ZamanGames.App.Views;

/// <summary>
/// Draws one libretro frame. The core's pixels are converted to BGRA and written into a
/// WriteableBitmap that is only recreated when the frame size changes, so a running core can push
/// frames at full speed without allocating a bitmap per frame.
/// </summary>
public partial class FrameSurface : UserControl
{
    private WriteableBitmap? _bitmap;

    public FrameSurface() => InitializeComponent();

    /// <summary>Frames drawn so far; a renderer that silently draws nothing is a bug worth seeing.</summary>
    public int FramesDrawn { get; private set; }

    public void Render(LibretroFrame frame)
    {
        ArgumentNullException.ThrowIfNull(frame);

        if (frame.Width <= 0 || frame.Height <= 0)
        {
            return;
        }

        if (_bitmap is null || _bitmap.PixelWidth != frame.Width || _bitmap.PixelHeight != frame.Height)
        {
            _bitmap = new WriteableBitmap(frame.Width, frame.Height, 96, 96, PixelFormats.Bgra32, null);
            Surface.Source = _bitmap;
        }

        var pixels = LibretroFrameConverter.ToBgra(frame);
        _bitmap.WritePixels(
            new System.Windows.Int32Rect(0, 0, frame.Width, frame.Height),
            pixels,
            frame.Width * LibretroFrameConverter.BytesPerOutputPixel,
            0);

        FramesDrawn++;
    }
}
