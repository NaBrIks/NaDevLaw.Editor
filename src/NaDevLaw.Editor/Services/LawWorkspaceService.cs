using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using NaDevLaw.Editor.Models;

namespace NaDevLaw.Editor.Services;

public sealed partial class LawWorkspaceService
{
    private readonly LawEditorOptions _options;
    private readonly ILogger<LawWorkspaceService> _logger;
    private readonly Dictionary<string, string> _pendingToolFiles = new(StringComparer.OrdinalIgnoreCase);

    [GeneratedRegex(@"\[Freq:\s*\d", RegexOptions.IgnoreCase)]
    private static partial Regex AuditTagRegex();

    [GeneratedRegex(@"([A-Za-z]:\\|/Users/[^/\s]+/|/home/[^/\s]+/)", RegexOptions.IgnoreCase)]
    private static partial Regex ConstitutionLeakRegex();

    public LawRepositorySnapshot Snapshot { get; private set; } = new();

    public LawWorkspaceService(LawEditorOptions options, ILogger<LawWorkspaceService> logger)
    {
        _options = options;
        _logger = logger;
        Reload();
    }

    public bool HasDirtyFiles =>
        _pendingToolFiles.Count > 0
        || Snapshot.RootDocs.Any(d => d.IsDirty)
        || Snapshot.Domains.Any(d => d.ReadmeDoc?.IsDirty == true)
        || Snapshot.Domains.SelectMany(d => d.Files).Any(f => f.IsDirty);

    public int TotalRulesCount => Snapshot.Domains.SelectMany(d => d.Files).Sum(f => f.Rules.Count);

    public void Reload()
    {
        var root = Path.GetFullPath(_options.RepositoryPath);
        if (!Directory.Exists(root)) throw new DirectoryNotFoundException($"Repository path not found: {root}");

        _pendingToolFiles.Clear();
        var snapshot = new LawRepositorySnapshot { RepositoryPath = root };

        foreach (var rootDocName in new[] { "README.md", "AGENTS.md" })
        {
            var docPath = Path.Combine(root, rootDocName);
            if (!File.Exists(docPath)) continue;
            var content = File.ReadAllText(docPath, Encoding.UTF8);
            snapshot.RootDocs.Add(new LawDocFile
            {
                RelativePath = rootDocName, FullPath = docPath, DomainFolder = "_Root",
                DisplayTitle = rootDocName, Content = content, OriginalLineCount = LawDocFile.CountLines(content)
            });
        }

        var corePath = Path.Combine(root, "00_CORE_INVARIANTS.md");
        if (File.Exists(corePath))
        {
            var coreFile = LawMarkdownCodec.Parse("00_CORE_INVARIANTS.md", corePath, "00_Core", File.ReadAllText(corePath, Encoding.UTF8));
            snapshot.Domains.Add(new LawDomain { FolderName = "00_Core", DisplayTitle = "00. Ядро инвариантов", Files = [coreFile] });
        }

        foreach (var dir in Directory.GetDirectories(root).OrderBy(Path.GetFileName, StringComparer.Ordinal))
        {
            var folderName = Path.GetFileName(dir);
            if (!Regex.IsMatch(folderName, @"^0[1-9]_")) continue;

            var readmePath = Path.Combine(dir, "README.md");
            LawDocFile? readmeDoc = null;
            if (File.Exists(readmePath))
            {
                var rc = File.ReadAllText(readmePath, Encoding.UTF8);
                readmeDoc = new LawDocFile
                {
                    RelativePath = Path.GetRelativePath(root, readmePath).Replace('\\', '/'), FullPath = readmePath,
                    DomainFolder = folderName, DisplayTitle = "README.md", Content = rc, OriginalLineCount = LawDocFile.CountLines(rc)
                };
            }

            var mdFiles = Directory.GetFiles(dir, "*.md", SearchOption.TopDirectoryOnly)
                .Where(p => !string.Equals(Path.GetFileName(p), "README.md", StringComparison.OrdinalIgnoreCase)
                         && !string.Equals(Path.GetFileName(p), "AGENTS.md", StringComparison.OrdinalIgnoreCase))
                .OrderBy(Path.GetFileName, StringComparer.Ordinal)
                .ToList();

            if (mdFiles.Count == 0 && readmeDoc is null) continue;

            var domain = new LawDomain { FolderName = folderName, DisplayTitle = ReadDomainTitle(dir, folderName), ReadmeDoc = readmeDoc };
            foreach (var fullPath in mdFiles)
            {
                var rel = Path.GetRelativePath(root, fullPath);
                domain.Files.Add(LawMarkdownCodec.Parse(rel, fullPath, folderName, File.ReadAllText(fullPath, Encoding.UTF8)));
            }

            snapshot.Domains.Add(domain);
        }

        Snapshot = snapshot;
        RefreshReferences();
        ValidateAll();
    }

    public void RefreshReferences()
    {
        var root = Snapshot.RepositoryPath;
        var guardMap = GuardSnippetParser.ParseGuards(root, _pendingToolFiles);
        var allMdTexts = Directory.GetFiles(root, "*.md", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}.git{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
            .Select(p => (Rel: Path.GetRelativePath(root, p).Replace('\\', '/'), Text: File.ReadAllText(p, Encoding.UTF8)))
            .ToList();

        foreach (var file in Snapshot.Domains.SelectMany(d => d.Files))
        {
            foreach (var rule in file.Rules)
            {
                rule.GuardSnippets = guardMap.TryGetValue(rule.Id, out var snippets) ? snippets : [];
                rule.IsGuardedInChecker = rule.GuardSnippets.Count > 0;
                var pattern = new Regex($@"\b{Regex.Escape(rule.Id)}\b");
                rule.ReferencedInFiles = allMdTexts
                    .Where(item => !string.Equals(item.Rel, file.RelativePath, StringComparison.OrdinalIgnoreCase) && pattern.IsMatch(item.Text))
                    .Select(item => item.Rel)
                    .ToList();
            }
        }
    }

    public void MoveRule(LawFile sourceFile, Guid ruleKey, LawFile targetFile, int targetIndex)
    {
        var oldIndex = sourceFile.Rules.FindIndex(r => r.InternalKey == ruleKey);
        if (oldIndex < 0) return;

        var rule = sourceFile.Rules[oldIndex];
        sourceFile.Rules.RemoveAt(oldIndex);

        if (ReferenceEquals(sourceFile, targetFile))
        {
            if (oldIndex < targetIndex) targetIndex--;
            targetIndex = Math.Clamp(targetIndex, 0, targetFile.Rules.Count);
            targetFile.Rules.Insert(targetIndex, rule);
            sourceFile.IsDirty = true;
            ValidateAll();
            return;
        }

        var oldId = rule.Id;
        var wasGuarded = rule.IsGuardedInChecker;
        rule.Prefix = targetFile.RulePrefix;
        rule.Number = GetNextFreeNumber(targetFile);
        var newId = rule.Id;

        targetFile.Rules.Insert(Math.Clamp(targetIndex, 0, targetFile.Rules.Count), rule);
        sourceFile.IsDirty = true;
        targetFile.IsDirty = true;
        Snapshot.PendingRenames.Add(new LawRenameRecord(oldId, newId, sourceFile.RelativePath, targetFile.RelativePath, wasGuarded));
        if (!string.Equals(oldId, newId, StringComparison.Ordinal))
            ApplyIdMapAcrossRepository(new Dictionary<string, string>(StringComparer.Ordinal) { [oldId] = newId });
        RefreshReferences();
        ValidateAll();
    }

    public LawRule AddRule(LawFile targetFile)
    {
        var rule = new LawRule
        {
            Prefix = targetFile.RulePrefix,
            Number = GetNextFreeNumber(targetFile),
            Title = "Новое правило",
            Body = "Короткая проверяемая формулировка правила.",
            BadExample = "Типичное нарушение.",
            GoodExample = "Эталонное решение."
        };
        targetFile.Rules.Add(rule);
        targetFile.IsDirty = true;
        ValidateAll();
        return rule;
    }

    public void DeleteRule(LawFile sourceFile, Guid ruleKey)
    {
        var idx = sourceFile.Rules.FindIndex(r => r.InternalKey == ruleKey);
        if (idx < 0) return;
        sourceFile.Rules.RemoveAt(idx);
        sourceFile.IsDirty = true;
        ValidateAll();
    }

    public LawRenumberResult RenumberAll()
    {
        var idMap = new Dictionary<string, string>(StringComparer.Ordinal);
        var renames = new List<LawRenameRecord>();

        foreach (var file in Snapshot.Domains.SelectMany(d => d.Files))
        {
            for (var i = 0; i < file.Rules.Count; i++)
            {
                var rule = file.Rules[i];
                var oldId = rule.Id;
                var newNumber = i + 1;
                if (rule.Prefix == file.RulePrefix && rule.Number == newNumber)
                {
                    continue;
                }

                rule.Prefix = file.RulePrefix;
                rule.Number = newNumber;
                file.IsDirty = true;
                idMap[oldId] = rule.Id;
                var rec = new LawRenameRecord(oldId, rule.Id, file.RelativePath, file.RelativePath, rule.IsGuardedInChecker);
                renames.Add(rec);
                Snapshot.PendingRenames.Add(rec);
            }
        }

        var (mdUpdated, pyUpdated) = idMap.Count > 0 ? ApplyIdMapAcrossRepository(idMap) : (0, 0);
        RefreshReferences();
        ValidateAll();
        return new LawRenumberResult(renames.Count, mdUpdated, pyUpdated, renames);
    }

    public static string ReplaceIdsTwoPass(string text, IReadOnlyDictionary<string, string> idMap)
    {
        if (string.IsNullOrEmpty(text) || idMap.Count == 0)
        {
            return text;
        }

        var ordered = idMap
            .Where(kv => !string.Equals(kv.Key, kv.Value, StringComparison.Ordinal))
            .OrderByDescending(kv => kv.Key.Length)
            .ToList();
        if (ordered.Count == 0)
        {
            return text;
        }

        var current = text;
        var tokens = new List<(string Token, string NewId)>(ordered.Count);
        for (var i = 0; i < ordered.Count; i++)
        {
            var token = $"__NADEVLAW_RENUM_{i}__";
            var updated = Regex.Replace(current, $@"\b{Regex.Escape(ordered[i].Key)}\b", token);
            if (!string.Equals(updated, current, StringComparison.Ordinal))
            {
                current = updated;
                tokens.Add((token, ordered[i].Value));
            }
        }

        foreach (var (token, newId) in tokens)
        {
            current = current.Replace(token, newId, StringComparison.Ordinal);
        }

        return current;
    }

    public void MarkDirty(LawFile file)
    {
        file.IsDirty = true;
        ValidateAll();
    }

    public void MarkDocDirty(LawDocFile doc)
    {
        doc.IsDirty = true;
        ValidateAll();
    }

    public IEnumerable<LawDocFile> AllDocs()
    {
        foreach (var doc in Snapshot.RootDocs)
        {
            yield return doc;
        }

        foreach (var domain in Snapshot.Domains)
        {
            if (domain.ReadmeDoc is not null)
            {
                yield return domain.ReadmeDoc;
            }
        }
    }

    public void ValidateAll()
    {
        var issues = new List<LawValidationIssue>();
        foreach (var doc in AllDocs())
        {
            if (string.Equals(doc.DomainFolder, "09_Automatable_Guards", StringComparison.OrdinalIgnoreCase)) continue;
            if (AuditTagRegex().IsMatch(doc.Content))
                issues.Add(new("error", doc.RelativePath, "Найден запрещённый тег [Freq: ...]"));
            foreach (Match m in ConstitutionLeakRegex().Matches(doc.Content))
            {
                issues.Add(new("error", doc.RelativePath, $"Локальная утечка '{m.Value}' (CONSTITUTION_LEAK)"));
                break;
            }
        }

        foreach (var file in Snapshot.Domains.SelectMany(d => d.Files))
        {
            var text = LawMarkdownCodec.Serialize(file);
            var lines = LawMarkdownCodec.CountLines(file);
            if (lines > 150)
                issues.Add(new("error", file.RelativePath, $"Превышен лимит 150 строк ({lines})"));
            if (string.Equals(file.RelativePath, "00_CORE_INVARIANTS.md", StringComparison.OrdinalIgnoreCase)
                && (file.Rules.Count < 15 || file.Rules.Count > 20))
                issues.Add(new("error", file.RelativePath, $"В ядре должно быть 15..20 инвариантов (сейчас {file.Rules.Count})"));
            if (AuditTagRegex().IsMatch(text))
                issues.Add(new("error", file.RelativePath, "Найден запрещённый тег [Freq: ...]"));
            foreach (Match m in ConstitutionLeakRegex().Matches(text))
            {
                issues.Add(new("error", file.RelativePath, $"Локальная утечка '{m.Value}' (CONSTITUTION_LEAK)"));
                break;
            }
            foreach (var rule in file.Rules.Where(r => string.IsNullOrWhiteSpace(r.BadExample) || string.IsNullOrWhiteSpace(r.GoodExample)))
                issues.Add(new("error", file.RelativePath, $"{rule.Id}: заполни оба блока НЕЛЬЗЯ и НАДО"));
        }

        Snapshot.Issues = issues;
    }

    public async Task<int> SaveAllAsync(CancellationToken ct = default)
    {
        ValidateAll();
        var savedCount = 0;
        var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        foreach (var doc in AllDocs().Where(d => d.IsDirty))
        {
            await WriteAtomicAsync(doc.FullPath, doc.Content, utf8NoBom, ct);
            doc.IsDirty = false;
            doc.OriginalLineCount = doc.LineCount;
            savedCount++;
            _logger.LogInformation("Saved doc {Path}", doc.RelativePath);
        }

        foreach (var file in Snapshot.Domains.SelectMany(d => d.Files).Where(f => f.IsDirty))
        {
            await WriteAtomicAsync(file.FullPath, LawMarkdownCodec.Serialize(file), utf8NoBom, ct);
            file.IsDirty = false;
            file.OriginalLineCount = LawMarkdownCodec.CountLines(file);
            savedCount++;
            _logger.LogInformation("Saved {Path}", file.RelativePath);
        }

        foreach (var (relPath, pyText) in _pendingToolFiles)
        {
            var fullPath = Path.Combine(Snapshot.RepositoryPath, relPath.Replace('/', Path.DirectorySeparatorChar));
            await WriteAtomicAsync(fullPath, pyText, utf8NoBom, ct);
            savedCount++;
            _logger.LogInformation("Saved tool {Path}", relPath);
        }

        _pendingToolFiles.Clear();
        Snapshot.PendingRenames.Clear();
        RefreshReferences();
        ValidateAll();
        return savedCount;
    }

    public async Task<string> GetGitDiffAsync(CancellationToken ct = default)
    {
        var (exit, output) = await RunProcessAsync("git", ["-C", Snapshot.RepositoryPath, "diff"], Snapshot.RepositoryPath, ct);
        return exit == 0 ? output : $"[git diff exit {exit}]\n{output}";
    }

    public async Task<(int ExitCode, string Output)> RunCheckerAsync(CancellationToken ct = default)
    {
        var scriptPath = Path.Combine(Snapshot.RepositoryPath, "tools", "check-constitution.py");
        return await RunProcessAsync("python", [scriptPath, Snapshot.RepositoryPath], Snapshot.RepositoryPath, ct);
    }

    private (int MdUpdated, int PyUpdated) ApplyIdMapAcrossRepository(IReadOnlyDictionary<string, string> idMap)
    {
        var mdUpdated = 0;
        foreach (var file in Snapshot.Domains.SelectMany(d => d.Files))
        {
            var changed = false;
            var np = ReplaceIdsTwoPass(file.Preamble, idMap);
            if (!string.Equals(np, file.Preamble, StringComparison.Ordinal)) { file.Preamble = np; changed = true; }
            var nt = ReplaceIdsTwoPass(file.TrailingMarkdown, idMap);
            if (!string.Equals(nt, file.TrailingMarkdown, StringComparison.Ordinal)) { file.TrailingMarkdown = nt; changed = true; }
            foreach (var r in file.Rules)
            {
                var rt = ReplaceIdsTwoPass(r.Title, idMap);
                var rb = ReplaceIdsTwoPass(r.Body, idMap);
                var rbad = ReplaceIdsTwoPass(r.BadExample, idMap);
                var rgood = ReplaceIdsTwoPass(r.GoodExample, idMap);
                if (rt != r.Title || rb != r.Body || rbad != r.BadExample || rgood != r.GoodExample)
                {
                    r.Title = rt; r.Body = rb; r.BadExample = rbad; r.GoodExample = rgood; changed = true;
                }
            }

            if (changed) { file.IsDirty = true; mdUpdated++; }
        }

        foreach (var doc in AllDocs())
        {
            var updated = ReplaceIdsTwoPass(doc.Content, idMap);
            if (!string.Equals(updated, doc.Content, StringComparison.Ordinal)) { doc.Content = updated; doc.IsDirty = true; mdUpdated++; }
        }

        var pyUpdated = 0;
        var toolsDir = Path.Combine(Snapshot.RepositoryPath, "tools");
        if (Directory.Exists(toolsDir))
        {
            foreach (var pyPath in Directory.GetFiles(toolsDir, "*.py", SearchOption.TopDirectoryOnly))
            {
                var rel = Path.GetRelativePath(Snapshot.RepositoryPath, pyPath).Replace('\\', '/');
                var orig = _pendingToolFiles.TryGetValue(rel, out var pending) ? pending : File.ReadAllText(pyPath, Encoding.UTF8);
                var updated = ReplaceIdsTwoPass(orig, idMap);
                if (!string.Equals(updated, orig, StringComparison.Ordinal)) { _pendingToolFiles[rel] = updated; pyUpdated++; }
            }
        }

        return (mdUpdated, pyUpdated);
    }

    private static int GetNextFreeNumber(LawFile targetFile) =>
        targetFile.Rules.Count == 0 ? 1 : targetFile.Rules.Max(r => r.Number) + 1;

    private static async Task WriteAtomicAsync(string fullPath, string content, Encoding encoding, CancellationToken ct)
    {
        var tempPath = fullPath + ".tmp";
        await File.WriteAllTextAsync(tempPath, content, encoding, ct);
        File.Move(tempPath, fullPath, overwrite: true);
    }

    private static string ReadDomainTitle(string dir, string fallback)
    {
        var readme = Path.Combine(dir, "README.md");
        if (!File.Exists(readme))
        {
            return fallback;
        }

        var firstLine = File.ReadLines(readme, Encoding.UTF8).FirstOrDefault();
        return firstLine is not null && firstLine.StartsWith("# ", StringComparison.Ordinal)
            ? firstLine[2..].Trim().Replace("Домен ", string.Empty)
            : fallback;
    }

    private static async Task<(int ExitCode, string Output)> RunProcessAsync(string fileName, string[] args, string workingDir, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName, WorkingDirectory = workingDir,
            RedirectStandardOutput = true, RedirectStandardError = true,
            UseShellExecute = false, CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8
        };
        foreach (var arg in args) { psi.ArgumentList.Add(arg); }
        using var process = Process.Start(psi) ?? throw new InvalidOperationException($"Failed to start {fileName}");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        await process.WaitForExitAsync(ct);
        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        return (process.ExitCode, string.IsNullOrWhiteSpace(stderr) ? stdout : $"{stdout}\n{stderr}".Trim());
    }
}
