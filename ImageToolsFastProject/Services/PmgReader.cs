using System.Text;
using ImageToolsFast.Models;

namespace ImageToolsFast.Services;

public sealed class PmgReader
{
    public PmgHeader Read(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var br = new BinaryReader(stream);

        ushort count = br.ReadUInt16();
        var entries = new PngEntry[count];

        for (int i = 0; i < count; i++)
        {
            byte nameLength = br.ReadByte();
            var nameBytes = br.ReadBytes(23);
            int safeLength = Math.Min(nameLength, (byte)23);
            string name = Encoding.ASCII.GetString(nameBytes, 0, safeLength);

            int pngEnd = name.IndexOf(".png", StringComparison.OrdinalIgnoreCase);
            if (pngEnd >= 0)
                name = name[..(pngEnd + 4)];

            entries[i] = new PngEntry
            {
                FileName = name,
                Offset = br.ReadUInt32(),
                Size = br.ReadUInt32()
            };
        }

        for (int i = 0; i < entries.Length; i++)
        {
            stream.Position = entries[i].Offset;
            _ = br.ReadUInt16();
            uint width = br.ReadUInt32();
            uint height = br.ReadUInt32();

            entries[i] = entries[i] with
            {
                Width = width,
                Height = height
            };
        }

        return new PmgHeader
        {
            FileName = Path.GetFileName(path),
            InfoArray = entries
        };
    }
}
