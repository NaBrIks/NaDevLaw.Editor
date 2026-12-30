namespace NaDevLaw.Editor.Models;

public sealed record LawRenumberResult(
    int RulesRenamed,
    int MdFilesUpdated,
    int PyFilesUpdated,
    IReadOnlyList<LawRenameRecord> Renames);
