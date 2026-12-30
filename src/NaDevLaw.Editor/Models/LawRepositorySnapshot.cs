namespace NaDevLaw.Editor.Models;

public sealed class LawRepositorySnapshot
{
    public string RepositoryPath { get; set; } = string.Empty;
    public List<LawDocFile> RootDocs { get; set; } = [];
    public List<LawDomain> Domains { get; set; } = [];
    public List<LawValidationIssue> Issues { get; set; } = [];
    public List<LawRenameRecord> PendingRenames { get; set; } = [];
}
