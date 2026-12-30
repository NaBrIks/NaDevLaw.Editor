using System.Text;
using System.Text.RegularExpressions;
using NaDevLaw.Editor.Models;

namespace NaDevLaw.Editor.Services;

public static partial class LawMarkdownCodec
{
    [GeneratedRegex(@"^###\s+([A-Z]+)-(\d+):\s*(.+?)\s*$")]
    private static partial Regex RuleHeaderRegex();

    [GeneratedRegex(@"^-\s*\*\*НЕЛЬЗЯ:\*\*\s*(.*)$")]
    private static partial Regex BadLineRegex();

    [GeneratedRegex(@"^-\s*\*\*НАДО:\*\*\s*(.*)$")]
    private static partial Regex GoodLineRegex();

    [GeneratedRegex(@"^##\s+")]
    private static partial Regex SectionHeaderRegex();

    public static LawFile Parse(string relativePath, string fullPath, string domainKey, string content)
    {
        var normalized = content.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var file = new LawFile
        {
            RelativePath = relativePath.Replace('\\', '/'),
            FullPath = fullPath,
            DomainKey = domainKey,
            OriginalLineCount = normalized.TrimEnd('\n').Split('\n').Length
        };

        var preambleLines = new List<string>();
        var trailingLines = new List<string>();
        var inTrailing = false;
        LawRule? current = null;
        var bodyLines = new List<string>();

        void FlushRule()
        {
            if (current is null)
            {
                return;
            }

            current.Body = string.Join('\n', bodyLines).Trim();
            file.Rules.Add(current);
            bodyLines.Clear();
            current = null;
        }

        foreach (var line in lines)
        {
            if (inTrailing)
            {
                trailingLines.Add(line);
                continue;
            }

            var headerMatch = RuleHeaderRegex().Match(line);
            if (headerMatch.Success)
            {
                FlushRule();
                current = new LawRule
                {
                    Prefix = headerMatch.Groups[1].Value,
                    Number = int.Parse(headerMatch.Groups[2].Value),
                    Title = headerMatch.Groups[3].Value.Trim()
                };
                continue;
            }

            if (current is null)
            {
                if (file.Title.Length == 0 && line.StartsWith("# ", StringComparison.Ordinal))
                {
                    file.Title = line[2..].Trim();
                }
                else
                {
                    preambleLines.Add(line);
                }

                continue;
            }

            if (SectionHeaderRegex().IsMatch(line))
            {
                FlushRule();
                inTrailing = true;
                trailingLines.Add(line);
                continue;
            }

            var badMatch = BadLineRegex().Match(line);
            if (badMatch.Success)
            {
                current.BadExample = badMatch.Groups[1].Value.Trim();
                continue;
            }

            var goodMatch = GoodLineRegex().Match(line);
            if (goodMatch.Success)
            {
                current.GoodExample = goodMatch.Groups[1].Value.Trim();
                continue;
            }

            bodyLines.Add(line);
        }

        FlushRule();

        file.Preamble = string.Join('\n', preambleLines).Trim();
        file.TrailingMarkdown = string.Join('\n', trailingLines).Trim();
        file.RulePrefix = file.Rules.FirstOrDefault()?.Prefix ?? "RULE";
        return file;
    }

    public static string Serialize(LawFile file)
    {
        var sb = new StringBuilder();
        sb.Append("# ").Append(file.Title.Trim()).Append('\n');

        if (!string.IsNullOrWhiteSpace(file.Preamble))
        {
            sb.Append('\n').Append(file.Preamble.Replace("\r\n", "\n").Trim()).Append('\n');
        }

        foreach (var rule in file.Rules)
        {
            sb.Append('\n')
                .Append("### ")
                .Append(rule.Id)
                .Append(": ")
                .Append(rule.Title.Trim())
                .Append('\n');

            if (!string.IsNullOrWhiteSpace(rule.Body))
            {
                sb.Append(rule.Body.Replace("\r\n", "\n").Trim()).Append('\n');
            }

            sb.Append("- **НЕЛЬЗЯ:** ").Append(rule.BadExample.Replace("\r\n", " ").Trim()).Append('\n');
            sb.Append("- **НАДО:** ").Append(rule.GoodExample.Replace("\r\n", " ").Trim()).Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(file.TrailingMarkdown))
        {
            sb.Append('\n').Append(file.TrailingMarkdown.Replace("\r\n", "\n").Trim()).Append('\n');
        }

        return sb.ToString();
    }

    public static int CountLines(LawFile file)
    {
        var text = Serialize(file).TrimEnd('\n');
        return text.Length == 0 ? 0 : text.Split('\n').Length;
    }
}
