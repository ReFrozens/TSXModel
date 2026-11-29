using System.Drawing;

namespace ImageToolsFast.Models;

public sealed class JmxaImageHeader
{
    public string Path { get; init; } = "";
    public ushort ImagesCount { get; init; }
    public JmxaImageInfo[] InfoArray { get; init; } = [];
}

public sealed class JmxaImageInfo
{
    public string JmpFiles { get; init; } = "";
    public string JmxaFiles { get; init; } = "";
    public uint Offset { get; init; }
    public uint Size { get; init; }
    public byte[] Jxa { get; init; } = [];
    public JmxaBitmapHeader BitmapHeader { get; init; } = new();
}

public sealed class JmxaBitmapHeader
{
    public JmxaBitmapInfo[] InfoArray { get; init; } = [];
    public Color[] Palette { get; init; } = [];
}

public sealed class JmxaBitmapInfo
{
    public string? FileName { get; init; }
    public ushort Width { get; init; }
    public ushort Height { get; init; }
    public ushort X { get; init; }
    public ushort Y { get; init; }
    public uint Size { get; init; }
    public uint Offset { get; init; }
    public int InnerWidth { get; init; }
    public int InnerHeight { get; init; }
    public int Unknown { get; init; }
    public JmxaBitmapHeader? Parent { get; init; }
}
