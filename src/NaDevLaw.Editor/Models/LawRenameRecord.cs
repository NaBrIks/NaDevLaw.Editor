namespace NaDevLaw.Editor.Models;

public sealed record LawRenameRecord(
    string OldId,
    string NewId,
    string SourceFile,
    string TargetFile,
    bool WasGuarded);
