using System.Text;

namespace ImageToolsFast.Services;

internal static class BinaryReaderExtensions
{
    public static string ReadAsciiFixed(BinaryReader br, int length)
    {
        var bytes = br.ReadBytes(length);
        var count = Array.IndexOf(bytes, (byte)0);
        if (count < 0) count = bytes.Length;
        return Encoding.ASCII.GetString(bytes, 0, count);
    }
}
