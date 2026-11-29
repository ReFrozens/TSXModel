namespace ImageToolsFast.Models;

public sealed record ImageEntry(
    int Index,
    string FileName,
    int Count,
    string Kind
);
