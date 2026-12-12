using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Independent runtime audit tests for the Tree-sitter library reality.
/// These tests DO NOT rely on fixture expectations — they verify runtime behavior directly.
public class GrammarRuntimeAuditTests
{
    private readonly TreeSitterLibraryRealityAuditor _auditor = new();

    // ─── Full Audit ───────────────────────────────────────────────────────────

    [Fact]
    public void FullAudit_Runs_WithoutException_And_ProducesReport()
    {
        var report = _auditor.RunFullAudit();
        Assert.NotNull(report);
        Assert.True(report.TotalRegistered > 0, "Registry must have at least one language");
    }

    [Fact]
    public void FullAudit_TotalRegistered_Is_53()
    {
        var report = _auditor.RunFullAudit();
        Assert.Equal(53, report.TotalRegistered);
    }

    // ─── Native Library Reality ───────────────────────────────────────────────

    [Fact]
    public void NativeLibrary_Status_IsReported_Honestly()
    {
        var report = _auditor.RunFullAudit();
        // We don't assert true/false — just that the field is populated honestly
        // In the standard environment without a bundled tree-sitter.dll, this is false
        bool nativeLoaded = report.NativeLibraryLoaded;

        // If native is loaded, at least some grammars should report it
        if (nativeLoaded)
        {
            Assert.True(report.TotalNativeLibraryLoaded > 0);
        }
        else
        {
            // No native grammars should be created without the library
            Assert.Equal(0, report.TotalNativeParserCreated);
        }
    }

    [Fact]
    public void NativeLibrary_Load_Failure_MustNot_ClassifyLanguagesAsNative()
    {
        var report = _auditor.RunFullAudit();
        if (!report.NativeLibraryLoaded)
        {
            // No language must be NATIVE_TREE_SITTER_AST without the library
            int nativeCount = report.Languages.Count(l => l.Classification == "NATIVE_TREE_SITTER_AST");
            Assert.Equal(0, nativeCount);
        }
    }

    // ─── Grammar Asset Reality ────────────────────────────────────────────────

    [Fact]
    public void GrammarAssets_MustNot_Be_Overcounted()
    {
        var report = _auditor.RunFullAudit();
        // In the standard project, no per-language grammar DLLs are bundled
        // So grammar assets should be 0 unless a developer explicitly places them
        int assetsFound = report.TotalGrammarAssetsFound;

        // Verify that assets reported as found actually exist on disk
        var claimedAssets = report.Languages.Where(l => l.GrammarAssetFound);
        foreach (var lang in claimedAssets)
        {
            Assert.True(
                System.IO.File.Exists(lang.GrammarAssetPath),
                $"Language {lang.LanguageId} claims grammar asset at {lang.GrammarAssetPath} but file does not exist"
            );
        }
    }

    // ─── Managed Fallback Detection ───────────────────────────────────────────

    [Fact]
    public void ParseGeneric_Languages_MustBe_ClassifiedAs_ParserOnlyFallback()
    {
        var report = _auditor.RunFullAudit();

        // These languages use ParseGeneric() → flat translation_unit, zero children if native is not loaded
        var genericLangs = new[]
        {
            "go", "java", "cpp", "c", "php", "ruby", "swift", "kotlin", "dart", "lua",
            "bash", "haskell", "elixir", "erlang", "scala", "julia", "r", "zig", "solidity",
            "sql", "html", "css", "json", "yaml", "toml", "markdown", "vim", "clojure", "lisp",
            "ocaml", "fsharp", "groovy", "objc", "perl", "protobuf", "verilog", "vhdl",
            "wgsl", "pascal", "fortran", "powershell", "cmake", "dockerfile", "graphql",
            "elm", "nix", "latex", "glsl"
        };

        foreach (var lang in genericLangs)
        {
            var entry = report.Languages.FirstOrDefault(l => l.LanguageId == lang);
            if (entry == null) continue; // Language might not be registered

            if (entry.NativeParserCreated && entry.ParseSucceeded && entry.MeaningfulStructuralNodes)
            {
                Assert.Equal("NATIVE_TREE_SITTER_AST", entry.Classification);
            }
            else
            {
                Assert.True(
                    entry.Classification is "PARSER_ONLY_MANAGED_FALLBACK" or "REGISTRY_ONLY" or "UNSUPPORTED",
                    $"Language '{lang}' uses ParseGeneric() but was classified as '{entry.Classification}'. Expected PARSER_ONLY_MANAGED_FALLBACK."
                );
            }
        }
    }

    [Fact]
    public void ParseGeneric_Languages_MustHave_ZeroOrFewChildren()
    {
        var report = _auditor.RunFullAudit();
        var genericLangs = new[]
        {
            "go", "java", "cpp", "c", "php", "ruby", "swift", "kotlin", "dart", "lua",
            "bash", "haskell", "sql", "html", "css", "json", "yaml", "toml"
        };

        foreach (var lang in genericLangs)
        {
            var entry = report.Languages.FirstOrDefault(l => l.LanguageId == lang);
            if (entry == null) continue;

            if (entry.NativeParserCreated && entry.ParseSucceeded && entry.MeaningfulStructuralNodes)
            {
                Assert.True(entry.ChildNodeCount > 0);
            }
            else
            {
                Assert.True(
                    entry.ChildNodeCount == 0,
                    $"ParseGeneric for '{lang}' should produce 0 children, got {entry.ChildNodeCount}"
                );
            }
        }
    }

    // ─── Managed Structural Languages ────────────────────────────────────────

    [Fact]
    public void Python_MustProduceStructuralNodes()
    {
        var report = _auditor.RunFullAudit();
        var py = report.Languages.First(l => l.LanguageId == "python");

        if (py.Classification == "NATIVE_TREE_SITTER_AST") return;

        Assert.True(py.ChildNodeCount > 0, "Python parser must produce structural children");
        Assert.True(py.MeaningfulStructuralNodes, "Python must have meaningful structural nodes");
        Assert.Equal("MANAGED_PYTHON_TOKENIZER", py.ManagedFallbackKind);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", py.Classification);
    }

    [Fact]
    public void TypeScript_MustProduceStructuralNodes()
    {
        var report = _auditor.RunFullAudit();
        var ts = report.Languages.First(l => l.LanguageId == "typescript");

        if (ts.Classification == "NATIVE_TREE_SITTER_AST") return;

        Assert.True(ts.ChildNodeCount > 0, "TypeScript parser must produce structural children");
        Assert.Equal("MANAGED_TYPESCRIPT_TOKENIZER", ts.ManagedFallbackKind);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", ts.Classification);
    }

    [Fact]
    public void JavaScript_Uses_SameHandler_As_TypeScript()
    {
        var report = _auditor.RunFullAudit();
        var js = report.Languages.First(l => l.LanguageId == "javascript");

        if (js.Classification == "NATIVE_TREE_SITTER_AST") return;

        Assert.Equal("MANAGED_TYPESCRIPT_TOKENIZER", js.ManagedFallbackKind);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", js.Classification);
    }

    [Fact]
    public void Rust_MustProduceStructuralNodes()
    {
        var report = _auditor.RunFullAudit();
        var rs = report.Languages.First(l => l.LanguageId == "rust");

        if (rs.Classification == "NATIVE_TREE_SITTER_AST") return;

        Assert.True(rs.ChildNodeCount > 0, "Rust parser must produce structural children");
        Assert.Equal("MANAGED_RUST_TOKENIZER", rs.ManagedFallbackKind);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", rs.Classification);
    }

    // ─── CSharp — Compiler Grade ──────────────────────────────────────────────

    [Fact]
    public void CSharp_MustBe_CompilerGrade_Via_Roslyn()
    {
        var report = _auditor.RunFullAudit();
        var cs = report.Languages.First(l => l.LanguageId == "csharp");

        Assert.Equal("COMPILER_GRADE_SEMANTIC_INTELLIGENCE", cs.Classification);
        Assert.Equal("ROSLYN_COMPILER", cs.ManagedFallbackKind);
    }

    // ─── Anti-Overclaiming Rules ──────────────────────────────────────────────

    [Fact]
    public void NoLanguage_MustBe_NATIVE_TREE_SITTER_Without_GrammarAsset()
    {
        var report = _auditor.RunFullAudit();
        var wronglyClassified = report.Languages
            .Where(l => l.Classification == "NATIVE_TREE_SITTER_AST" && !l.GrammarAssetFound)
            .ToList();

        Assert.Empty(wronglyClassified);
    }

    [Fact]
    public void NoLanguage_MustBe_DEEP_SEMANTIC_Without_InterProceduralProof()
    {
        var report = _auditor.RunFullAudit();
        int deepCount = report.Languages.Count(l => l.Classification == "DEEP_SEMANTIC_INTELLIGENCE");
        // Deep semantic requires inter-procedural DFG + cross-file — currently 0 languages
        Assert.Equal(0, deepCount);
    }

    [Fact]
    public void TotalClassifications_MustSum_ToTotalRegistered()
    {
        var report = _auditor.RunFullAudit();
        int sum = report.CountCompilerGrade + report.CountDeepSemantic +
                  report.CountPartialSemantic + report.CountNativeTreeSitter +
                  report.CountStructuralAstManaged + report.CountParserOnlyFallback +
                  report.CountRegistryOnly + report.CountUnsupported;

        Assert.Equal(report.TotalRegistered, sum);
    }

    // ─── Alias Detection ─────────────────────────────────────────────────────

    [Fact]
    public void JavaScript_And_TypeScript_Are_Separate_Registry_Entries_But_Share_Handler()
    {
        var report = _auditor.RunFullAudit();
        var js = report.Languages.First(l => l.LanguageId == "javascript");
        var ts = report.Languages.First(l => l.LanguageId == "typescript");

        // Both are registered separately
        Assert.NotEqual(js.LanguageId, ts.LanguageId);
        // But use the same managed handler
        Assert.Equal(js.ManagedFallbackKind, ts.ManagedFallbackKind);
    }

    // ─── Root Node Type Verification ──────────────────────────────────────────

    [Fact]
    public void Python_RootNodeType_Is_Module()
    {
        var result = TreeSitterNative.ParseManaged("python",
            "def foo():\n    return 1\n");
        Assert.Equal("module", result.Type);
    }

    [Fact]
    public void TypeScript_RootNodeType_Is_Program()
    {
        var result = TreeSitterNative.ParseManaged("typescript",
            "interface Foo { x: number; }");
        Assert.Equal("program", result.Type);
    }

    [Fact]
    public void Rust_RootNodeType_Is_SourceFile()
    {
        var result = TreeSitterNative.ParseManaged("rust",
            "fn main() { unsafe { } }");
        Assert.Equal("source_file", result.Type);
    }

    [Fact]
    public void GenericLanguage_RootNodeType_Is_TranslationUnit()
    {
        var result = TreeSitterNative.ParseManaged("go",
            "package main\nfunc main() {}");
        Assert.Equal("translation_unit", result.Type);
    }

    [Fact]
    public void GenericLanguage_RootNode_Has_ZeroChildren()
    {
        var result = TreeSitterNative.ParseManaged("java",
            "public class Hello { public static void main(String[] args) {} }");
        Assert.Equal("translation_unit", result.Type);
        Assert.Empty(result.Children);
    }
}
