using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace NaDevLaw.Editor.Services;

public static partial class SimpleMarkdownRenderer
{
    [GeneratedRegex(@"^(\s{0,3})(#{1,4})\s+(.+)$")]
    private static partial Regex HeadingRegex();

    [GeneratedRegex(@"^\s*([-*_])(?:\s*\1){2,}\s*$")]
    private static partial Regex HorizontalRuleRegex();

    [GeneratedRegex(@"^\s*[-*]\s+(.+)$")]
    private static partial Regex UnorderedItemRegex();

    [GeneratedRegex(@"^\s*\d+[.)]\s+(.+)$")]
    private static partial Regex OrderedItemRegex();

    [GeneratedRegex(@"^\s*\|?[\s:-]+\|[\s|:-]*$")]
    private static partial Regex TableSeparatorRegex();

    [GeneratedRegex(@"`([^`]+)`")]
    private static partial Regex InlineCodeRegex();

    [GeneratedRegex(@"\*\*([^*]+)\*\*")]
    private static partial Regex BoldRegex();

    [GeneratedRegex(@"(?<!\*)\*([^*]+)\*(?!\*)")]
    private static partial Regex ItalicRegex();

    [GeneratedRegex(@"\[([^\]]+)\]\(([^)\s]+)\)")]
    private static partial Regex LinkRegex();

    public static string ToHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        var normalized = markdown.Replace("\r\n", "\n").Replace('\r', '\n');
        var lines = normalized.Split('\n');
        var sb = new StringBuilder(normalized.Length + 256);

        var inCode = false;
        var inUl = false;
        var inOl = false;
        var inBlockquote = false;
        var i = 0;

        void CloseLists()
        {
            if (inUl)
            {
                sb.AppendLine("</ul>");
                inUl = false;
            }

            if (inOl)
            {
                sb.AppendLine("</ol>");
                inOl = false;
            }
        }

        void CloseBlockquote()
        {
            if (inBlockquote)
            {
                sb.AppendLine("</blockquote>");
                inBlockquote = false;
            }
        }

        while (i < lines.Length)
        {
            var rawLine = lines[i];

            if (rawLine.TrimStart().StartsWith("```", StringComparison.Ordinal))
            {
                CloseLists();
                CloseBlockquote();
                if (!inCode)
                {
                    inCode = true;
                    sb.AppendLine("<pre><code>");
                }
                else
                {
                    inCode = false;
                    sb.AppendLine("</code></pre>");
                }

                i++;
                continue;
            }

            if (inCode)
            {
                sb.AppendLine(WebUtility.HtmlEncode(rawLine));
                i++;
                continue;
            }

            if (string.IsNullOrWhiteSpace(rawLine))
            {
                CloseLists();
                CloseBlockquote();
                i++;
                continue;
            }

            if (rawLine.Contains('|') && i + 1 < lines.Length && TableSeparatorRegex().IsMatch(lines[i + 1]))
            {
                CloseLists();
                CloseBlockquote();
                i = RenderTable(lines, i, sb);
                continue;
            }

            var heading = HeadingRegex().Match(rawLine);
            if (heading.Success)
            {
                CloseLists();
                CloseBlockquote();
                var level = heading.Groups[2].Value.Length;
                sb.Append("<h").Append(level).Append('>')
                  .Append(RenderInline(heading.Groups[3].Value.Trim()))
                  .Append("</h").Append(level).AppendLine(">");
                i++;
                continue;
            }

            if (HorizontalRuleRegex().IsMatch(rawLine))
            {
                CloseLists();
                CloseBlockquote();
                sb.AppendLine("<hr />");
                i++;
                continue;
            }

            if (rawLine.TrimStart().StartsWith('>'))
            {
                CloseLists();
                if (!inBlockquote)
                {
                    inBlockquote = true;
                    sb.AppendLine("<blockquote>");
                }

                var quoteContent = rawLine.TrimStart()[1..].TrimStart();
                sb.Append("<p>").Append(RenderInline(quoteContent)).AppendLine("</p>");
                i++;
                continue;
            }

            CloseBlockquote();

            var ul = UnorderedItemRegex().Match(rawLine);
            if (ul.Success)
            {
                if (inOl)
                {
                    sb.AppendLine("</ol>");
                    inOl = false;
                }

                if (!inUl)
                {
                    inUl = true;
                    sb.AppendLine("<ul>");
                }

                sb.Append("<li>").Append(RenderInline(ul.Groups[1].Value)).AppendLine("</li>");
                i++;
                continue;
            }

            var ol = OrderedItemRegex().Match(rawLine);
            if (ol.Success)
            {
                if (inUl)
                {
                    sb.AppendLine("</ul>");
                    inUl = false;
                }

                if (!inOl)
                {
                    inOl = true;
                    sb.AppendLine("<ol>");
                }

                sb.Append("<li>").Append(RenderInline(ol.Groups[1].Value)).AppendLine("</li>");
                i++;
                continue;
            }

            CloseLists();
            sb.Append("<p>").Append(RenderInline(rawLine.Trim())).AppendLine("</p>");
            i++;
        }

        if (inCode)
        {
            sb.AppendLine("</code></pre>");
        }

        CloseLists();
        CloseBlockquote();
        return sb.ToString();
    }

    private static int RenderTable(string[] lines, int startIndex, StringBuilder sb)
    {
        var headers = SplitTableRow(lines[startIndex]);
        sb.AppendLine("<table><thead><tr>");
        foreach (var h in headers)
        {
            sb.Append("<th>").Append(RenderInline(h)).AppendLine("</th>");
        }

        sb.AppendLine("</tr></thead><tbody>");
        var i = startIndex + 2;
        while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) && lines[i].Contains('|'))
        {
            var cells = SplitTableRow(lines[i]);
            sb.AppendLine("<tr>");
            foreach (var c in cells)
            {
                sb.Append("<td>").Append(RenderInline(c)).AppendLine("</td>");
            }

            sb.AppendLine("</tr>");
            i++;
        }

        sb.AppendLine("</tbody></table>");
        return i;
    }

    private static string[] SplitTableRow(string line)
    {
        var trimmed = line.Trim();
        if (trimmed.StartsWith('|'))
        {
            trimmed = trimmed[1..];
        }

        if (trimmed.EndsWith('|'))
        {
            trimmed = trimmed[..^1];
        }

        return trimmed.Split('|').Select(c => c.Trim()).ToArray();
    }

    private static string RenderInline(string rawText)
    {
        var encoded = WebUtility.HtmlEncode(rawText);
        var codePlaceholders = new List<string>();

        encoded = InlineCodeRegex().Replace(encoded, m =>
        {
            var idx = codePlaceholders.Count;
            codePlaceholders.Add($"<code>{m.Groups[1].Value}</code>");
            return $"\u0000CODE{idx}\u0000";
        });

        encoded = LinkRegex().Replace(encoded, m =>
        {
            var label = m.Groups[1].Value;
            var href = m.Groups[2].Value;
            if (href.StartsWith("javascript:", StringComparison.OrdinalIgnoreCase))
            {
                return label;
            }

            return $"<a href=\"{href}\" target=\"_blank\" rel=\"noopener noreferrer\">{label}</a>";
        });

        encoded = BoldRegex().Replace(encoded, "<strong>$1</strong>");
        encoded = ItalicRegex().Replace(encoded, "<em>$1</em>");

        for (var i = 0; i < codePlaceholders.Count; i++)
        {
            encoded = encoded.Replace($"\u0000CODE{i}\u0000", codePlaceholders[i], StringComparison.Ordinal);
        }

        return encoded;
    }
}
