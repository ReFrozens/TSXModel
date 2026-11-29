namespace ImageToolsFast.Models;

public sealed class PmgHeader
{
    public string FileName { get; init; } = "";
    public PngEntry[] InfoArray { get; init; } = [];
}

public sealed record PngEntry
{
    public string FileName { get; init; } = "";
    public uint Offset { get; init; }
    public uint Size { get; init; }
    public uint Width { get; init; }
    public uint Height { get; init; }
}
