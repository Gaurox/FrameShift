using System.Drawing;
using System.IO;

namespace FrameShift.Windows.Helpers;

public static class ImageBitmapHelper
{
    public static (int Width, int Height) GetImageInfo(string path)
    {
        using var stream = File.OpenRead(path);
        using var image = Image.FromStream(stream, false, false);
        ApplyOrientation(image);
        return (image.Width, image.Height);
    }

    internal static void ApplyOrientation(Image image)
    {
        const int orientationTag = 0x0112;
        if (!image.PropertyIdList.Contains(orientationTag)) return;
        var bytes = image.GetPropertyItem(orientationTag)?.Value;
        if (bytes is not { Length: >= 2 }) return;
        var transform = BitConverter.ToUInt16(bytes) switch
        {
            2 => RotateFlipType.RotateNoneFlipX,
            3 => RotateFlipType.Rotate180FlipNone,
            4 => RotateFlipType.RotateNoneFlipY,
            5 => RotateFlipType.Rotate90FlipX,
            6 => RotateFlipType.Rotate90FlipNone,
            7 => RotateFlipType.Rotate270FlipX,
            8 => RotateFlipType.Rotate270FlipNone,
            _ => RotateFlipType.RotateNoneFlipNone
        };
        if (transform != RotateFlipType.RotateNoneFlipNone) image.RotateFlip(transform);
    }

    public static Bitmap LoadBitmap(string path)
    {
        using var stream = File.OpenRead(path);
        using var image = Image.FromStream(stream, false, false);
        ApplyOrientation(image);
        return new Bitmap(image);
    }
}
