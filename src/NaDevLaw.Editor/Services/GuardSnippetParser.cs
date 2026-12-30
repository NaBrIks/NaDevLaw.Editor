using System.Text;
using System.Text.RegularExpressions;
using NaDevLaw.Editor.Models;

namespace NaDevLaw.Editor.Services;

public static partial class GuardSnippetParser
{
    [GeneratedRegex(@"^@guard\(([^)]*)\)")]
    private static partial Regex GuardDecoratorRegex();

    [GeneratedRegex(@"[""']([A-Z]+-\d+)[""']")]
    private static partial Regex QuotedRuleIdRegex();

    [GeneratedRegex(@"^def\s+([A-Za-z_]\w*)\s*\(")]
    private static partial Regex DefRegex();

    public static Dictionary<string, List<LawGuardSnippet>> ParseGuards(
        string repoRoot,
        IReadOnlyDictionary<string, string>? overrides = null)
    {
        var result = new Dictionary<string, List<LawGuardSnippet>>(StringComparer.Ordinal);
        const string relPath = "tools/check-project.py";
        string? text = null;

        if (overrides is not null && overrides.TryGetValue(relPath, out var overridden))
        {
            text = overridden;
        }
        else
        {
            var fullPath = Path.Combine(repoRoot, "tools", "check-project.py");
            if (File.Exists(fullPath))
            {
                text = File.ReadAllText(fullPath, Encoding.UTF8);
            }
        }

        if (string.IsNullOrEmpty(text))
        {
            return result;
        }

        var lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        var i = 0;

        while (i < lines.Length)
        {
            var match = GuardDecoratorRegex().Match(lines[i]);
            if (!match.Success)
            {
                i++;
                continue;
            }

            var startIdx = i;
            var ids = QuotedRuleIdRegex().Matches(match.Groups[1].Value)
                .Select(m => m.Groups[1].Value)
                .Distinct(StringComparer.Ordinal)
                .ToList();

            var fnName = string.Empty;
            var scan = i + 1;
            while (scan < lines.Length)
            {
                var cur = lines[scan];
                if (scan > startIdx + 1 && IsTopLevelBoundary(cur))
                {
                    break;
                }

                if (fnName.Length == 0)
                {
                    var defMatch = DefRegex().Match(cur);
                    if (defMatch.Success)
                    {
                        fnName = defMatch.Groups[1].Value;
                    }
                }

                scan++;
            }

            var endIdx = scan - 1;
            while (endIdx > startIdx && string.IsNullOrWhiteSpace(lines[endIdx]))
            {
                endIdx--;
            }

            var code = string.Join('\n', lines[startIdx..(endIdx + 1)]);
            var snippet = new LawGuardSnippet(relPath, fnName, startIdx + 1, ids, code);

            foreach (var id in ids)
            {
                if (!result.TryGetValue(id, out var list))
                {
                    list = [];
                    result[id] = list;
                }

                list.Add(snippet);
            }

            i = Math.Max(scan, startIdx + 1);
        }

        return result;
    }

    private static bool IsTopLevelBoundary(string line) =>
        line.StartsWith("@guard(", StringComparison.Ordinal)
        || line.StartsWith("def ", StringComparison.Ordinal)
        || line.StartsWith("class ", StringComparison.Ordinal)
        || line.StartsWith("if __name__", StringComparison.Ordinal);
}
