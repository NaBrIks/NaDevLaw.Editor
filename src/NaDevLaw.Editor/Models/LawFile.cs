namespace NaDevLaw.Editor.Models;

public sealed class LawFile
{
    public string RelativePath { get; set; } = string.Empty;
    public string FullPath { get; set; } = string.Empty;
    public string DomainKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Preamble { get; set; } = string.Empty;
    public string RulePrefix { get; set; } = "RULE";
    public List<LawRule> Rules { get; set; } = [];
    public string TrailingMarkdown { get; set; } = string.Empty;
    public bool IsDirty { get; set; }
    public int OriginalLineCount { get; set; }
}
