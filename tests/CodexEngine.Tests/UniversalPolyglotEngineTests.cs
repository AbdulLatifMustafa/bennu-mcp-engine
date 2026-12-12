using System;
using System.IO;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class UniversalPolyglotEngineTests
{
    [Fact]
    public void TestTreeSitterGrammarRegistry_RegistersOver50LanguagesDynamically()
    {
        var registry = TreeSitterGrammarRegistry.Instance;
        var grammars = registry.GetAllRegisteredGrammars();

        Assert.NotNull(grammars);
        Assert.True(grammars.Count >= 50, $"Expected at least 50 registered languages, found {grammars.Count}");

        var pyGrammar = registry.ResolveByExtension("test.py");
        Assert.NotNull(pyGrammar);
        Assert.Equal("python", pyGrammar.LanguageId);

        var goGrammar = registry.ResolveByExtension("main.go");
        Assert.NotNull(goGrammar);
        Assert.Equal("go", goGrammar.LanguageId);

        var javaGrammar = registry.ResolveByExtension("App.java");
        Assert.NotNull(javaGrammar);
        Assert.Equal("java", javaGrammar.LanguageId);
    }

    [Fact]
    public void TestUniversalTreeSitterAST_PreservesHierarchicalNativeIdentity()
    {
        string code = "def hello():\n    return 'world'";
        var tsNode = TreeSitterNative.Parse("python", code);
        var ast = UniversalTreeSitterAST.FromTreeSitterNode("python", "python", tsNode);

        Assert.NotNull(ast);
        Assert.Equal("python", ast.Language);
        Assert.NotNull(ast.Root);
        Assert.True(ast.TotalNodes > 0);
        Assert.Equal("module", ast.Root.NodeType);
    }

    [Fact]
    public void TestUniversalSemanticExtractor_ExtractsSymbolsAndScopesWithoutCustomBackend()
    {
        string code = "def compute(x):\n    val = x + 10\n    return val";
        var tsNode = TreeSitterNative.Parse("python", code);
        var ast = UniversalTreeSitterAST.FromTreeSitterNode("python", "python", tsNode);

        var extractor = new UniversalSemanticExtractor();
        var model = extractor.ExtractSemanticModel(ast, "compute.py");

        Assert.NotNull(model);
        Assert.Equal("python", model.Language);
        Assert.NotEmpty(model.Symbols);
        Assert.NotEmpty(model.Scopes);
    }

    [Fact]
    public void TestUniversalLanguageRealityAuditor_GeneratesReportWithoutHardcoding()
    {
        var auditor = new UniversalLanguageRealityAuditor();
        var results = auditor.RunAudit();

        Assert.NotNull(results);
        Assert.True(results.Count >= 50);

        string dir = AppContext.BaseDirectory;
        var di = new DirectoryInfo(dir);
        string slnDir = dir;
        while (di != null)
        {
            if (di.GetFiles("*.sln").Any() || di.GetDirectories(".git").Any())
            {
                slnDir = di.FullName;
                break;
            }
            di = di.Parent!;
        }

        Assert.True(File.Exists(Path.Combine(dir, "REALITY_REPORT.md")) || File.Exists(Path.Combine(slnDir, "REALITY_REPORT.md")), "REALITY_REPORT.md must exist");
        Assert.True(File.Exists(Path.Combine(dir, "REALITY_REPORT.json")) || File.Exists(Path.Combine(slnDir, "REALITY_REPORT.json")), "REALITY_REPORT.json must exist");
    }
}
