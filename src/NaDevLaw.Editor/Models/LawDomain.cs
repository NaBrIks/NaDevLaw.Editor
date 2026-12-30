namespace NaDevLaw.Editor.Models;

public sealed class LawDomain
{
    public string FolderName { get; set; } = string.Empty;
    public string DisplayTitle { get; set; } = string.Empty;
    public LawDocFile? ReadmeDoc { get; set; }
    public List<LawFile> Files { get; set; } = [];
}
