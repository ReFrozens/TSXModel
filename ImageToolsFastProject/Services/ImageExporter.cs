using System.Drawing;
using System.Drawing.Imaging;
using System.Text;
using ImageToolsFast.Models;

namespace ImageToolsFast.Services;

public sealed class ImageExporter
{
    private readonly JmxaBitmapDecoder _decoder = new();

    public void ExportJmxaFrames(string jmxaPath, JmxaImageHeader header, string outputRoot)
    {
        Directory.CreateDirectory(outputRoot);

        foreach (var group in header.InfoArray)
        {
            string groupName = Path.GetFileNameWithoutExtension(group.JmpFiles);
            string groupDir = Path.Combine(outputRoot, groupName);
            Directory.CreateDirectory(groupDir);

            foreach (var info in group.BitmapHeader.InfoArray)
            {
                if (string.IsNullOrWhiteSpace(info.FileName))
                    continue;

                string output = Path.Combine(groupDir, info.FileName);
                if (File.Exists(output))
                    continue;

                using var bitmap = _decoder.Decode(jmxaPath, info);
                bitmap.Save(output, ImageFormat.Bmp);
            }

            ExportJmpAndJxp(jmxaPath, group.BitmapHeader, groupDir);
        }
    }

    private static void WriteAsciiFixed(BinaryWriter bw, string value, int length)
    {
        byte[] bytes = Encoding.ASCII.GetBytes(value);
        int count = Math.Min(bytes.Length, length);
        bw.Write((byte)count);
        bw.Write(bytes, 0, count);
        if (length - 1 - count > 0)
            bw.Write(new byte[length - 1 - count]);
    }

    private void ExportJmpAndJxp(string jmxaPath, JmxaBitmapHeader info, string outputDir)
    {
        var entries = new List<(string Name, ushort Width, ushort Height, ushort X, ushort Y,
                                uint Size, uint Offset, uint InnerWidth, uint InnerHeight, byte[] Data)>();

        Bitmap? mainModel = null;

        foreach (var item in info.InfoArray)
        {
            if (string.IsNullOrWhiteSpace(item.FileName))
                continue;

            using var bitmap = _decoder.Decode(jmxaPath, item);

            if (item.FileName.StartsWith("12-1.", StringComparison.Ordinal))
                mainModel = new Bitmap(bitmap);

            Point p = FindMarkerBounds(bitmap, out Size s);
            byte[] data = Get8BppBytes(bitmap, p, s);

            entries.Add((
                item.FileName,
                bitmap.Width > ushort.MaxValue ? ushort.MaxValue : (ushort)bitmap.Width,
                bitmap.Height > ushort.MaxValue ? ushort.MaxValue : (ushort)bitmap.Height,
                (ushort)Math.Clamp(p.X, 0, ushort.MaxValue),
                (ushort)Math.Clamp(p.Y, 0, ushort.MaxValue),
                (uint)data.Length,
                0,
                (uint)Math.Max(0, s.Width),
                (uint)Math.Max(0, s.Height),
                data
            ));
        }

        if (entries.Count == 0 || mainModel is null)
            return;

        const int headerFixed = 14;
        const int recordSize = 40;
        int headerLength = headerFixed + recordSize * entries.Count + 1024;

        uint offset = (uint)headerLength;
        for (int i = 0; i < entries.Count; i++)
        {
            var e = entries[i];
            entries[i] = e with { Offset = offset };
            offset += e.Size;
        }

        using (var ms = new MemoryStream(capacity: checked((int)offset)))
        using (var bw = new BinaryWriter(ms, Encoding.ASCII, leaveOpen: true))
        {
            bw.Write((byte)'j');
            bw.Write((byte)'m');
            bw.Write(offset - (uint)headerLength);
            bw.Write((uint)headerLength);
            bw.Write((uint)entries.Count);

            foreach (var e in entries)
            {
                WriteAsciiFixed(bw, e.Name, 12);
                bw.Write(e.Width);
                bw.Write(e.Height);
                bw.Write(e.X);
                bw.Write(e.Y);
                bw.Write(e.Size);
                bw.Write(e.Offset);
                bw.Write(e.InnerWidth);
                bw.Write(e.InnerHeight);
                bw.Write((uint)1);
            }

            WritePalette(bw, mainModel.Palette);

            foreach (var e in entries)
                bw.Write(e.Data);

            File.WriteAllBytes(Path.Combine(outputDir, Path.GetFileName(outputDir) + ".jmp"), ms.ToArray());
        }

        using var jxp = new MemoryStream(80);
        using var jw = new BinaryWriter(jxp, Encoding.ASCII, leaveOpen: true);

        var groups = entries
            .Select(e => ParseGroupId(e.Name))
            .Where(x => x >= 0)
            .Distinct()
            .ToHashSet();

        for (int s = 0; s < 50; s++)
        {
            int count = entries.Count(e => ParseGroupId(e.Name) == s);
            jw.Write((byte)Math.Min(count, 255));
        }

        jw.Write(new byte[29]);
        int maxGroup = groups.Count == 0 ? 0 : groups.Max() + 1;
        jw.Write((byte)Math.Min(maxGroup, 255));

        File.WriteAllBytes(Path.Combine(outputDir, Path.GetFileName(outputDir) + ".jxp"), jxp.ToArray());
    }

    private static int ParseGroupId(string name)
    {
        int dash = name.IndexOf('-');
        return dash > 0 && int.TryParse(name[..dash], out int n) ? n : -1;
    }

    private static void WritePalette(BinaryWriter bw, ColorPalette palette)
    {
        for (int i = 0; i < 256; i++)
        {
            Color c = palette.Entries[i];
            bw.Write(c.B);
            bw.Write(c.G);
            bw.Write(c.R);
            bw.Write(c.A);
        }
    }

    private static Point FindMarkerBounds(Bitmap bitmap, out Size size)
    {
        int minX = bitmap.Width, minY = bitmap.Height;
        int maxX = -1, maxY = -1;

        var rect = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
        try
        {
            for (int y = 0; y < bitmap.Height; y++)
            {
                IntPtr row = data.Scan0 + y * data.Stride;
                byte[] line = new byte[bitmap.Width];
                System.Runtime.InteropServices.Marshal.Copy(row, line, 0, line.Length);

                for (int x = 0; x < line.Length; x++)
                {
                    Color c = bitmap.Palette.Entries[line[x]];
                    if (c.R == 255 && c.G == 0 && c.B == 0)
                    {
                        minX = Math.Min(minX, x);
                        minY = Math.Min(minY, y);
                        maxX = Math.Max(maxX, x);
                        maxY = Math.Max(maxY, y);
                    }
                }
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        if (maxX < 0)
        {
            size = bitmap.Size;
            return Point.Empty;
        }

        size = new Size(maxX - minX + 1, maxY - minY + 1);
        return new Point(minX, minY);
    }

    private static byte[] Get8BppBytes(Bitmap bitmap, Point point, Size size)
    {
        var result = new byte[checked(size.Width * size.Height)];
        var rect = new Rectangle(point, size);
        var data = bitmap.LockBits(rect, ImageLockMode.ReadOnly, PixelFormat.Format8bppIndexed);
        try
        {
            for (int y = 0; y < size.Height; y++)
            {
                var row = new byte[size.Width];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0 + y * data.Stride, row, 0, row.Length);
                Buffer.BlockCopy(row, 0, result, y * size.Width, size.Width);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
        return result;
    }
}
