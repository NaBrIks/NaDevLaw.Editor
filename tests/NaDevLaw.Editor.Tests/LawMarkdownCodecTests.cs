using Microsoft.Extensions.Logging.Abstractions;
using NaDevLaw.Editor.Models;
using NaDevLaw.Editor.Services;
using Xunit;

namespace NaDevLaw.Editor.Tests;

public sealed class LawMarkdownCodecTests
{
    [Fact]
    public void ParseAndSerialize_AllConstitutionFiles_PreservesRulesAndTrailingSections()
    {
        var (root, tempCreated) = ResolveOrCreateConstitutionFixture();
        try
        {
            var service = new LawWorkspaceService(
                new LawEditorOptions { RepositoryPath = root },
                NullLogger<LawWorkspaceService>.Instance);

            var files = service.Snapshot.Domains.SelectMany(d => d.Files).ToList();
            Assert.NotEmpty(files);
            Assert.Empty(service.Snapshot.Issues);

            foreach (var file in files)
            {
                Assert.NotEmpty(file.Rules);
                var serialized = LawMarkdownCodec.Serialize(file);
                var reparsed = LawMarkdownCodec.Parse(file.RelativePath, file.FullPath, file.DomainKey, serialized);

                Assert.Equal(file.Rules.Count, reparsed.Rules.Count);
                for (var i = 0; i < file.Rules.Count; i++)
                {
                    Assert.Equal(file.Rules[i].Id, reparsed.Rules[i].Id);
                    Assert.Equal(file.Rules[i].Title, reparsed.Rules[i].Title);
                    Assert.False(string.IsNullOrWhiteSpace(reparsed.Rules[i].BadExample));
                    Assert.False(string.IsNullOrWhiteSpace(reparsed.Rules[i].GoodExample));
                }
            }

            if (!tempCreated)
            {
                var stackFile = files.Single(f => f.RelativePath.EndsWith("01_DOTNET_BLAZOR_AND_HOSTING.md", StringComparison.OrdinalIgnoreCase));
                Assert.Contains("Чёрный список", LawMarkdownCodec.Serialize(stackFile));
            }
        }
        finally
        {
            DeleteIfTemp(root, tempCreated);
        }
    }

    [Fact]
    public void MoveRule_BetweenFiles_KeepsSourceIdsStableAndAssignsNextFreeTargetId()
    {
        var tempRoot = CreateMinimalRepoFixture();
        try
        {
            var source = LawMarkdownCodec.Parse(
                "01_Source.md",
                "01_Source.md",
                "01_Domain",
                """
                # Source

                ### SRC-01: First
                Body one.
                - **НЕЛЬЗЯ:** bad 1
                - **НАДО:** good 1

                ### SRC-02: Second
                Body two.
                - **НЕЛЬЗЯ:** bad 2
                - **НАДО:** good 2
                """);

            var target = LawMarkdownCodec.Parse(
                "02_Target.md",
                "02_Target.md",
                "02_Domain",
                """
                # Target

                ### TGT-01: Existing
                Body existing.
                - **НЕЛЬЗЯ:** bad t
                - **НАДО:** good t
                """);

            var service = new LawWorkspaceService(
                new LawEditorOptions { RepositoryPath = tempRoot },
                NullLogger<LawWorkspaceService>.Instance);

            var moving = source.Rules[0];
            service.MoveRule(source, moving.InternalKey, target, 1);

            Assert.Single(source.Rules);
            Assert.Equal("SRC-02", source.Rules[0].Id);
            Assert.Equal("Second", source.Rules[0].Title);

            Assert.Equal(2, target.Rules.Count);
            Assert.Equal("TGT-01", target.Rules[0].Id);
            Assert.Equal("TGT-02", target.Rules[1].Id);
            Assert.Equal("First", target.Rules[1].Title);
            Assert.Contains(service.Snapshot.PendingRenames, r => r.OldId == "SRC-01" && r.NewId == "TGT-02");
            Assert.DoesNotContain(service.Snapshot.PendingRenames, r => r.OldId == "SRC-02");
        }
        finally
        {
            DeleteIfTemp(tempRoot, isTemp: true);
        }
    }

    [Fact]
    public void MoveRule_WithinSameFile_KeepsIdsStable()
    {
        var tempRoot = CreateMinimalRepoFixture();
        try
        {
            var source = LawMarkdownCodec.Parse(
                "01_Source.md",
                "01_Source.md",
                "01_Domain",
                """
                # Source

                ### SRC-01: First
                Body one.
                - **НЕЛЬЗЯ:** bad 1
                - **НАДО:** good 1

                ### SRC-02: Second
                Body two.
                - **НЕЛЬЗЯ:** bad 2
                - **НАДО:** good 2
                """);

            var service = new LawWorkspaceService(
                new LawEditorOptions { RepositoryPath = tempRoot },
                NullLogger<LawWorkspaceService>.Instance);

            service.MoveRule(source, source.Rules[0].InternalKey, source, 2);

            Assert.Equal("SRC-02", source.Rules[0].Id);
            Assert.Equal("SRC-01", source.Rules[1].Id);
            Assert.Empty(service.Snapshot.PendingRenames);
        }
        finally
        {
            DeleteIfTemp(tempRoot, isTemp: true);
        }
    }

    [Fact]
    public void ReplaceIdsTwoPass_HandlesSwapsAndChainsWithoutCollision()
    {
        var input = "See CTRL-01, CTRL-02, CTRL-03 and @guard(\"CTRL-01\", \"CTRL-02\").";
        var map = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["CTRL-01"] = "CTRL-02",
            ["CTRL-02"] = "CTRL-03",
            ["CTRL-03"] = "CTRL-01"
        };

        var result = LawWorkspaceService.ReplaceIdsTwoPass(input, map);

        Assert.Equal("See CTRL-02, CTRL-03, CTRL-01 and @guard(\"CTRL-02\", \"CTRL-03\").", result);
    }

    [Fact]
    public void GuardSnippetParser_ParsesCheckProjectGuards()
    {
        var (root, tempCreated) = ResolveOrCreateConstitutionFixture();
        try
        {
            var guards = GuardSnippetParser.ParseGuards(root);

            Assert.True(guards.ContainsKey("CTRL-04"));
            Assert.Single(guards["CTRL-04"]);
            Assert.Contains("def check_ctrl_04_no_utf_icons", guards["CTRL-04"][0].Code);

            Assert.True(guards.ContainsKey("STACK-03"));
            Assert.True(guards.ContainsKey("DATA-05"));
            Assert.Equal(guards["STACK-03"][0].FunctionName, guards["DATA-05"][0].FunctionName);
        }
        finally
        {
            DeleteIfTemp(root, tempCreated);
        }
    }

    private static string? TryResolveLawRoot()
    {
        var env = Environment.GetEnvironmentVariable("NADEVLAW_REPO");
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(Path.Combine(env, "00_CORE_INVARIANTS.md")))
        {
            return Path.GetFullPath(env);
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        for (var depth = 0; depth < 8 && dir is not null; depth++, dir = dir.Parent)
        {
            var candidate = Path.Combine(dir.FullName, "NaDevLaw");
            if (File.Exists(Path.Combine(candidate, "00_CORE_INVARIANTS.md")))
            {
                return Path.GetFullPath(candidate);
            }
        }

        return null;
    }

    private static (string Root, bool IsTemp) ResolveOrCreateConstitutionFixture()
    {
        var real = TryResolveLawRoot();
        if (real is not null)
        {
            return (real, false);
        }

        return (CreateMinimalRepoFixture(), true);
    }

    private static string CreateMinimalRepoFixture()
    {
        var root = Path.Combine(Path.GetTempPath(), $"nadevlaw-editor-test-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        Directory.CreateDirectory(Path.Combine(root, "tools"));

        var coreBuilder = new System.Text.StringBuilder("# Core Invariants\n\n");
        for (var i = 1; i <= 15; i++)
        {
            coreBuilder.AppendLine($"### INV-{i:D2}: Invariant {i}");
            coreBuilder.AppendLine($"Rule body {i}.");
            coreBuilder.AppendLine($"- **НЕЛЬЗЯ:** bad {i}");
            coreBuilder.AppendLine($"- **НАДО:** good {i}");
            coreBuilder.AppendLine();
        }

        File.WriteAllText(Path.Combine(root, "00_CORE_INVARIANTS.md"), coreBuilder.ToString());
        File.WriteAllText(
            Path.Combine(root, "tools", "check-project.py"),
            """
            @guard("STACK-03", "DATA-05")
            def check_stack_03_no_ef_core(ctx):
                return []

            @guard("CTRL-04")
            def check_ctrl_04_no_utf_icons(ctx):
                return []
            """);

        return root;
    }

    private static void DeleteIfTemp(string path, bool isTemp)
    {
        if (isTemp && Directory.Exists(path))
        {
            Directory.Delete(path, recursive: true);
        }
    }
}
