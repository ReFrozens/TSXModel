using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using ImageToolsFast.Models;

namespace ImageToolsFast.Services;

public sealed class JmxaBitmapDecoder
{
    public Bitmap Decode(string path, JmxaBitmapInfo info)
    {
        if (info.Width == 0 || info.Height == 0)
            throw new InvalidDataException($"Invalid bitmap size for {info.FileName}.");

        int innerWidth = Math.Clamp(info.InnerWidth, 0, info.Width);
        int innerHeight = Math.Clamp(info.InnerHeight, 0, info.Height);

        int posX = info.X;
        int posY = info.Y;

        if (posX + innerWidth > info.Width)
            posX = Math.Max(0, info.Width - innerWidth);
        if (posY + innerHeight > info.Height)
            posY = Math.Max(0, info.Height - innerHeight);

        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        stream.Position = info.Offset;

        byte[] pixels = new byte[checked((int)info.Size)];
        int read = stream.Read(pixels, 0, pixels.Length);
        if (read != pixels.Length)
            throw new EndOfStreamException();

        var bitmap = new Bitmap(info.Width, info.Height, PixelFormat.Format8bppIndexed);
        ApplyPalette(bitmap, info.Parent?.Palette);

        if (innerWidth > 0 && innerHeight > 0)
        {
            var rect = new Rectangle(posX, posY, innerWidth, innerHeight);
            var data = bitmap.LockBits(rect, ImageLockMode.WriteOnly, PixelFormat.Format8bppIndexed);
            try
            {
                int sourceStride = innerWidth;
                for (int y = 0; y < innerHeight; y++)
                {
                    IntPtr destination = data.Scan0 + y * data.Stride;
                    Marshal.Copy(pixels, y * sourceStride, destination, sourceStride);
                }
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
        }

        return bitmap;
    }

    private static void ApplyPalette(Bitmap bitmap, Color[]? colors)
    {
        if (colors is null || colors.Length == 0)
            return;

        var palette = bitmap.Palette;
        int count = Math.Min(256, colors.Length);
        for (int i = 0; i < count; i++)
            palette.Entries[i] = colors[i];
        bitmap.Palette = palette;
    }
}
