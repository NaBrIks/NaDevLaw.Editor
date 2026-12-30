namespace NaDevLaw.Editor.Models;

public sealed record LawValidationIssue(
    string Severity,
    string FilePath,
    string Message);
