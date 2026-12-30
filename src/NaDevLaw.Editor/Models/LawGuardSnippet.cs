namespace NaDevLaw.Editor.Models;

public sealed record LawGuardSnippet(
    string SourceFile,
    string FunctionName,
    int StartLine,
    IReadOnlyList<string> RuleIds,
    string Code);
