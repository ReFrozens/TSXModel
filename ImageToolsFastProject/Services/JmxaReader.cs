using System.Drawing;
using ImageToolsFast.Models;

namespace ImageToolsFast.Services;

public sealed class JmxaReader
{
    public JmxaImageHeader Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(stream);

        ushort imageCount = br.ReadUInt16();
        var images = new JmxaImageInfo[imageCount];

        for (int i = 0; i < imageCount; i++)
        {
            _ = br.ReadByte();
            ushort jmpId = br.ReadUInt16();
            ushort jmxaId = br.ReadUInt16();

            images[i] = new JmxaImageInfo
            {
                JmpFiles = $"{jmpId}.jmp",
                JmxaFiles = $"{jmxaId}.jmxa",
                Offset = br.ReadUInt32(),
                Size = br.ReadUInt32(),
                Jxa = br.ReadBytes(80)
            };
        }

        for (int i = 0; i < images.Length; i++)
        {
            stream.Position = images[i].Offset;

            _ = br.ReadBytes(10);
            uint bitmapCount = br.ReadUInt32();

            var bitmapInfo = new JmxaBitmapInfo[bitmapCount];
            int c = 0;
            int no = 0;

            for (int k = 0; k < bitmapCount; k++)
            {
                string? name = null;

                if (no > 1)
                {
                    while (no < images[i].Jxa.Length && images[i].Jxa[no] == 0)
                        no++;
                }

                int num = no < images[i].Jxa.Length ? images[i].Jxa[no] : 0;

                if (num > 0)
                {
                    c++;
                    name = $"{no:D2}-{c}.bmp";
                    if (c == num)
                    {
                        no++;
                        c = 0;
                    }
                }

                _ = br.ReadBytes(12);

                var item = new JmxaBitmapInfo
                {
                    FileName = name,
                    Width = br.ReadUInt16(),
                    Height = br.ReadUInt16(),
                    X = br.ReadUInt16(),
                    Y = br.ReadUInt16(),
                    Size = br.ReadUInt32(),
                    Offset = br.ReadUInt32() + images[i].Offset,
                    InnerWidth = br.ReadInt32(),
                    InnerHeight = br.ReadInt32(),
                    Unknown = br.ReadInt32()
                };

                bitmapInfo[k] = item;
            }

            var palette = new Color[256];
            for (int p = 0; p < palette.Length; p++)
            {
                byte b = br.ReadByte();
                byte g = br.ReadByte();
                byte r = br.ReadByte();
                _ = br.ReadByte();
                palette[p] = Color.FromArgb(r, g, b);
            }

            var header = new JmxaBitmapHeader
            {
                InfoArray = bitmapInfo,
                Palette = palette
            };

            // Immutable records are used elsewhere, so the parent is set by rebuilding the items.
            for (int k = 0; k < bitmapInfo.Length; k++)
            {
                var old = bitmapInfo[k];
                bitmapInfo[k] = new JmxaBitmapInfo
                {
                    FileName = old.FileName,
                    Width = old.Width,
                    Height = old.Height,
                    X = old.X,
                    Y = old.Y,
                    Size = old.Size,
                    Offset = old.Offset,
                    InnerWidth = old.InnerWidth,
                    InnerHeight = old.InnerHeight,
                    Unknown = old.Unknown,
                    Parent = header
                };
            }

            images[i] = new JmxaImageInfo
            {
                JmpFiles = images[i].JmpFiles,
                JmxaFiles = images[i].JmxaFiles,
                Offset = images[i].Offset,
                Size = images[i].Size,
                Jxa = images[i].Jxa,
                BitmapHeader = header
            };
        }

        return new JmxaImageHeader
        {
            Path = path,
            ImagesCount = imageCount,
            InfoArray = images
        };
    }
}
