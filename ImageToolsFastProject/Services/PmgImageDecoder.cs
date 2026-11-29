using System.Drawing;
using System.IO;

namespace ImageToolsFast.Services;

public sealed class PmgImageDecoder
{
    public Image Decode(string path, ImageToolsFast.Models.PngEntry info)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        stream.Position = checked((long)info.Offset + 10);

        int payloadLength = checked((int)info.Size - 10);
        byte[] payload = new byte[payloadLength];
        int read = stream.Read(payload, 0, payload.Length);
        if (read != payload.Length)
            throw new EndOfStreamException();

        using var ms = new MemoryStream(payload, writable: false);
        using var temp = Image.FromStream(ms, useEmbeddedColorManagement: false, validateImageData: true);
        return new Bitmap(temp);
    }
}
