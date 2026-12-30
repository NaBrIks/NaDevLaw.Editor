namespace NaDevLaw.Editor.Models;

public sealed class LawRule
{
    public Guid InternalKey { get; set; } = Guid.NewGuid();
    public string Prefix { get; set; } = "RULE";
    public int Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string BadExample { get; set; } = string.Empty;
    public string GoodExample { get; set; } = string.Empty;
    public bool IsGuardedInChecker { get; set; }
    public List<LawGuardSnippet> GuardSnippets { get; set; } = [];
    public List<string> ReferencedInFiles { get; set; } = [];

    public string Id => $"{Prefix}-{Number:D2}";
}
