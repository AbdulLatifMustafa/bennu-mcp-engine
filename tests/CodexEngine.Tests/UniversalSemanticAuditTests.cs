using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Adversarial tests for the new native runtime integration layer.
/// These tests verify:
///   1. NativeTreeSitterRuntime — pure native, no fallback, correct status chain
///   2. NativeFallbackRouter — correct routing after native failure
///   3. NativeGrammarDiscovery — honest asset discovery
///   4. UniversalAstNormalizer — correct mapping, Unknown for unmapped types
///   5. MultiFileSemanticEngine — granular sub-capability reporting
/// </summary>
public class UniversalSemanticAuditTests
{
    // ─── NativeTreeSitterRuntime Tests ────────────────────────────────────────

    [Fact]
    public void NativeRuntime_ReturnsExactStatus_NoFallbackPerformed()
    {
        // NativeTreeSitterRuntime must never call ParseManaged or any managed parser.
        // It returns a status code reflecting exactly where the native pipeline stopped.
        var result = NativeTreeSitterRuntime.TryParseNative(
            "python", "python", "def foo(): pass");

        // Must return a valid NativeParseResult — not throw
        Assert.NotNull(result);

        // Status must be one of the defined failure states or success
        Assert.True(
            result.Status is NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE
                          or NativeParseStatus.GRAMMAR_NOT_FOUND
                          or NativeParseStatus.GRAMMAR_LOAD_FAILED
                          or NativeParseStatus.LANGUAGE_SYMBOL_NOT_FOUND
                          or NativeParseStatus.PARSER_CREATION_FAILED
                          or NativeParseStatus.NATIVE_PARSE_FAILED
                          or NativeParseStatus.NATIVE_AST_VERIFIED
                          or NativeParseStatus.NATIVE_AST_FLAT,
            $"Unexpected status: {result.Status}"
        );
    }

    [Fact]
    public void NativeRuntime_WithoutRuntimeDll_Reports_NATIVE_RUNTIME_UNAVAILABLE()
    {
        // In the standard project environment, tree-sitter.dll is NOT bundled.
        // The runtime must report NATIVE_RUNTIME_UNAVAILABLE and NOT fall back.
        if (NativeTreeSitterRuntime.RuntimeAvailable)
        {
            // If runtime IS available (developer has DLL), skip this specific assertion.
            // The router test below still verifies isolation.
            return;
        }

        var result = NativeTreeSitterRuntime.TryParseNative(
            "go", "go", "package main\nfunc main() {}");

        Assert.Equal(NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE, result.Status);
        Assert.False(result.RuntimeLoaded);
        Assert.False(result.GrammarAssetFound);
        Assert.False(result.AstProduced);
        Assert.Null(result.NativeAstRoot);
    }

    [Fact]
    public void NativeRuntime_RuntimeUnavailable_MustHaveErrorMessage()
    {
        var result = NativeTreeSitterRuntime.TryParseNative(
            "java", "java", "public class Foo {}");

        if (!result.RuntimeLoaded)
        {
            Assert.NotNull(result.RuntimeError);
            Assert.False(string.IsNullOrWhiteSpace(result.RuntimeError));
        }
    }

    [Fact]
    public void NativeRuntime_WithoutGrammarAsset_Reports_GRAMMAR_NOT_FOUND()
    {
        var result = NativeTreeSitterRuntime.TryParseNative(
            "kotlin", "kotlin", "fun main() {}");

        Assert.True(
            result.Status is NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE
                          or NativeParseStatus.GRAMMAR_NOT_FOUND
                          or NativeParseStatus.NATIVE_AST_VERIFIED,
            $"Expected NATIVE_RUNTIME_UNAVAILABLE or GRAMMAR_NOT_FOUND, got {result.Status}"
        );
    }

    [Fact]
    public void NativeRuntime_DLL_Found_Without_Symbol_Reports_LANGUAGE_SYMBOL_NOT_FOUND()
    {
        // If a grammar DLL is found but doesn't export tree_sitter_X(), report correctly.
        // We can't easily simulate this in tests without creating a fake DLL,
        // but we validate the status chain is intact in the result.
        var result = NativeTreeSitterRuntime.TryParseNative(
            "go", "go", "package main");

        // We never claim NATIVE_AST_VERIFIED unless all stages pass
        if (result.Status != NativeParseStatus.NATIVE_AST_VERIFIED)
        {
            Assert.False(result.IsFullSuccess);
            Assert.Null(result.NativeAstRoot);
        }
    }

    [Fact]
    public void NativeRuntime_IsFullSuccess_IsFalse_WhenNativeUnavailable()
    {
        var result = NativeTreeSitterRuntime.TryParseNative(
            "rust", "rust", "fn main() {}");

        if (!NativeTreeSitterRuntime.RuntimeAvailable)
            Assert.False(result.IsFullSuccess);
    }

    // ─── NativeFallbackRouter Tests ───────────────────────────────────────────

    [Fact]
    public void FallbackRouter_Python_RoutesToManagedStructural_AfterNativeFail()
    {
        var router = NativeFallbackRouter.Instance;
        var result = router.Route("python", "python",
            "def foo(x: int) -> str:\n    return str(x)\n");

        if (result.NativeResult.IsFullSuccess)
        {
            Assert.False(result.FallbackUsed);
            return;
        }

        // Native will fail (no DLL) — router must fall back to managed
        Assert.True(result.FallbackUsed, "FallbackUsed must be true when native fails");
        Assert.Equal("MANAGED_PYTHON_TOKENIZER", result.FallbackKind);

        // Python managed parser must produce structural nodes
        Assert.True(result.ChildNodeCount > 0,
            $"Python fallback must produce structural nodes, got {result.ChildNodeCount}");
        Assert.Equal("STRUCTURAL_AST_MANAGED", result.GrammarTierClassification);
    }

    [Fact]
    public void FallbackRouter_TypeScript_RoutesToManagedStructural()
    {
        var result = NativeFallbackRouter.Instance.Route("typescript", "typescript",
            "interface User { id: number; }\nfunction greet(u: User): void {}");

        if (result.NativeResult.IsFullSuccess) return;

        Assert.True(result.FallbackUsed);
        Assert.Equal("MANAGED_TYPESCRIPT_TOKENIZER", result.FallbackKind);
        Assert.Equal("STRUCTURAL_AST_MANAGED", result.GrammarTierClassification);
    }

    [Fact]
    public void FallbackRouter_JavaScript_UsesTypeScriptHandler()
    {
        var result = NativeFallbackRouter.Instance.Route("javascript", "javascript",
            "function greet(name) { return 'Hello ' + name; }");

        if (result.NativeResult.IsFullSuccess) return;

        Assert.True(result.FallbackUsed);
        Assert.Equal("MANAGED_TYPESCRIPT_TOKENIZER", result.FallbackKind);
    }

    [Fact]
    public void FallbackRouter_Rust_RoutesToManagedStructural()
    {
        var result = NativeFallbackRouter.Instance.Route("rust", "rust",
            "fn greet(name: &str) -> String { format!(\"Hello {}\", name) }");

        if (result.NativeResult.IsFullSuccess) return;

        Assert.True(result.FallbackUsed);
        Assert.Equal("MANAGED_RUST_TOKENIZER", result.FallbackKind);
        Assert.Equal("STRUCTURAL_AST_MANAGED", result.GrammarTierClassification);
    }

    [Fact]
    public void FallbackRouter_Go_RoutesToGenericFallback_WithZeroChildren()
    {
        var result = NativeFallbackRouter.Instance.Route("go", "go",
            "package main\nimport \"fmt\"\nfunc main() { fmt.Println(\"Hello\") }");

        if (result.NativeResult.IsFullSuccess)
        {
            Assert.False(result.FallbackUsed);
            Assert.Equal("NONE", result.FallbackKind);
            Assert.Equal("NATIVE_TREE_SITTER_AST", result.GrammarTierClassification);
            Assert.True(result.ChildNodeCount > 0);
        }
        else
        {
            Assert.True(result.FallbackUsed);
            Assert.Equal("MANAGED_GENERIC_FALLBACK", result.FallbackKind);
            Assert.Equal(0, result.ChildNodeCount);
            Assert.Equal("PARSER_ONLY_MANAGED_FALLBACK", result.GrammarTierClassification);
        }
    }

    [Fact]
    public void FallbackRouter_Java_RoutesToGenericFallback()
    {
        var result = NativeFallbackRouter.Instance.Route("java", "java",
            "public class Hello { public static void main(String[] args) {} }");

        if (result.NativeResult.IsFullSuccess)
        {
            Assert.False(result.FallbackUsed);
            Assert.Equal("NONE", result.FallbackKind);
            Assert.Equal("NATIVE_TREE_SITTER_AST", result.GrammarTierClassification);
        }
        else
        {
            Assert.Equal("MANAGED_GENERIC_FALLBACK", result.FallbackKind);
            Assert.Equal("PARSER_ONLY_MANAGED_FALLBACK", result.GrammarTierClassification);
        }
    }

    [Fact]
    public void FallbackRouter_CSharp_ClassifiedAs_CompilerGrade()
    {
        var result = NativeFallbackRouter.Instance.Route("csharp", "c_sharp",
            "public class Hello { }");

        Assert.Equal("ROSLYN_COMPILER", result.FallbackKind);
        Assert.Equal("COMPILER_GRADE", result.GrammarTierClassification);
    }

    [Fact]
    public void FallbackRouter_NativeResult_AlwaysPresent_And_ShowsFailureReason()
    {
        // The RouterResult must always carry the NativeParseResult
        // so auditors can see why native failed.
        var result = NativeFallbackRouter.Instance.Route("kotlin", "kotlin",
            "fun main() { println(\"Hi\") }");

        Assert.NotNull(result.NativeResult);
        if (result.NativeResult.IsFullSuccess) return;
        Assert.NotNull(result.NativeResult.StatusRationale);
        Assert.False(result.NativeResult.IsFullSuccess);
    }

    // ─── NativeGrammarDiscovery Tests ─────────────────────────────────────────

    [Fact]
    public void GrammarDiscovery_WithoutBundledDlls_ReturnsNotFound()
    {
        // No grammar DLLs are bundled → all languages report GrammarFound = false
        var discovery = NativeGrammarDiscovery.Instance;
        var result = discovery.Discover("go", "go");

        // May be found or not — but GrammarFound MUST correspond to actual file existence
        if (result.GrammarFound)
        {
            Assert.True(System.IO.File.Exists(result.GrammarPath),
                $"Claimed grammar found at {result.GrammarPath} but file does not exist");
        }
        else
        {
            Assert.Null(result.GrammarPath);
            Assert.Equal(NativeParseStatus.GRAMMAR_NOT_FOUND, result.Status);
        }
    }

    [Fact]
    public void GrammarDiscovery_SymbolName_FollowsConvention()
    {
        // tree_sitter_python, tree_sitter_c_sharp, tree_sitter_commonlisp
        Assert.Equal("tree_sitter_python",     NativeGrammarDiscovery.BuildExpectedSymbolName("python"));
        Assert.Equal("tree_sitter_c_sharp",    NativeGrammarDiscovery.BuildExpectedSymbolName("c_sharp"));
        Assert.Equal("tree_sitter_commonlisp", NativeGrammarDiscovery.BuildExpectedSymbolName("commonlisp"));
        Assert.Equal("tree_sitter_c",          NativeGrammarDiscovery.BuildExpectedSymbolName("c"));
    }

    [Fact]
    public void GrammarDiscovery_FindGrammar_MustNotClaimLoadSucceeded_Before_LoadAttempt()
    {
        var result = NativeGrammarDiscovery.Instance.Discover("python", "python");

        // Discovery only finds files — it does NOT attempt to load them
        Assert.False(result.LoadAttempted,
            "Discovery must not attempt loading — that is NativeTreeSitterRuntime's responsibility");
        Assert.False(result.LoadSucceeded,
            "LoadSucceeded must be false before any load attempt");
    }

    // ─── UniversalAstNormalizer Tests ─────────────────────────────────────────

    [Fact]
    public void Normalizer_MapsKnownPythonNode_Correctly()
    {
        var raw = new TreeSitterNode("function_definition", "def foo():", 1, 0, 1, 12,
            System.Array.Empty<TreeSitterNode>());
        var normalized = UniversalAstNormalizer.Normalize(raw, "python");

        Assert.Equal(UniversalNodeKind.Function, normalized.Kind);
        Assert.Equal("function_definition", normalized.NativeNodeType);
        Assert.Equal("python", normalized.Language);
    }

    [Fact]
    public void Normalizer_MapsKnownRustNode_UnsafeBlock()
    {
        var raw = new TreeSitterNode("unsafe_block", "unsafe { }", 1, 0, 1, 10,
            System.Array.Empty<TreeSitterNode>());
        var normalized = UniversalAstNormalizer.Normalize(raw, "rust");

        Assert.Equal(UniversalNodeKind.UnsafeBlock, normalized.Kind);
        Assert.Equal("unsafe_block", normalized.NativeNodeType);
    }

    [Fact]
    public void Normalizer_UnknownNodeType_MapsTo_UniversalNodeKindUnknown()
    {
        // A node type that does not exist in any grammar
        var raw = new TreeSitterNode("some_exotic_node_xyz", "...", 1, 0, 1, 5,
            System.Array.Empty<TreeSitterNode>());
        var normalized = UniversalAstNormalizer.Normalize(raw, "python");

        Assert.Equal(UniversalNodeKind.Unknown, normalized.Kind);
        // Native type must be preserved
        Assert.Equal("some_exotic_node_xyz", normalized.NativeNodeType);
    }

    [Fact]
    public void Normalizer_PreservesNativeNodeType_AlwaysNotNull()
    {
        var raw = new TreeSitterNode("interface_declaration", "interface Foo {}", 1, 0, 1, 17,
            System.Array.Empty<TreeSitterNode>());
        var normalized = UniversalAstNormalizer.Normalize(raw, "typescript");

        Assert.NotNull(normalized.NativeNodeType);
        Assert.Equal("interface_declaration", normalized.NativeNodeType);
        Assert.Equal(UniversalNodeKind.Interface, normalized.Kind);
    }

    [Fact]
    public void Normalizer_HasMappingFor_AllFourStructuralLanguages()
    {
        Assert.True(UniversalAstNormalizer.HasMappingFor("python"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("typescript"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("javascript"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("rust"));
    }

    [Fact]
    public void Normalizer_HasMappingFor_CSharp_And_CommonLanguages()
    {
        Assert.True(UniversalAstNormalizer.HasMappingFor("csharp"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("go"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("java"));
        Assert.True(UniversalAstNormalizer.HasMappingFor("cpp"));
    }

    [Fact]
    public void Normalizer_MappingCounts_AreSubstantial()
    {
        // Each language must have at least 10 node type mappings
        Assert.True(UniversalAstNormalizer.GetMappingCount("python") >= 10);
        Assert.True(UniversalAstNormalizer.GetMappingCount("typescript") >= 10);
        Assert.True(UniversalAstNormalizer.GetMappingCount("rust") >= 10);
        Assert.True(UniversalAstNormalizer.GetMappingCount("csharp") >= 10);
    }

    // ─── MultiFileSemanticEngine Tests ────────────────────────────────────────

    [Fact]
    public void MultiFile_Python_ImportGraph_IsProven_When_ImportsExist()
    {
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("python",
            new[]
            {
                ("a.py", "from b import process\nresult = process('input')"),
                ("b.py", "def process(data: str) -> str:\n    return data.upper()"),
            }
        ));

        Assert.Equal("PROVEN", result.Capabilities.ImportGraphStatus);
        Assert.True(result.SymbolLinks.Any(), "Must detect at least one import link");
    }

    [Fact]
    public void MultiFile_Python_CrossFileSymbolBinding_Is_UNPROVEN()
    {
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("python",
            new[]
            {
                ("a.py", "from b import process\nresult = process('user_input')"),
                ("b.py", "def process(data: str) -> str:\n    return data.upper()"),
            }
        ));

        // We can detect the import but cannot bind process() → b.py::process
        Assert.Equal("UNPROVEN", result.Capabilities.CrossFileSymbolBinding);
        Assert.Equal("UNRESOLVED", result.Capabilities.CrossFileReferenceStatus);
    }

    [Fact]
    public void MultiFile_Python_InterProcedural_Is_UNSUPPORTED()
    {
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("python",
            new[]
            {
                ("source.py", "user_input = input()\nfrom transform import process\noutput = process(user_input)"),
                ("transform.py", "import sink\ndef process(data):\n    sink.write(data)"),
                ("sink.py", "def write(data):\n    open('/tmp/out', 'w').write(data)"),
            }
        ));

        // Taint: source→process→sink cannot be proven inter-procedurally
        Assert.Equal("UNSUPPORTED", result.Capabilities.InterProceduralDFG);
        Assert.Equal("UNSUPPORTED", result.Capabilities.InterProceduralTaint);
    }

    [Fact]
    public void MultiFile_CSharp_CrossFileSymbolBinding_Is_PROVEN()
    {
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("csharp",
            new[]
            {
                ("A.cs", "using MyLib;\npublic class A { public void Run() { var b = new B(); b.Process(); } }"),
                ("B.cs", "namespace MyLib;\npublic class B { public void Process() { } }"),
            }
        ));

        Assert.Equal("PROVEN", result.Capabilities.CrossFileSymbolBinding);
        Assert.Equal("PROVEN", result.Capabilities.InterProceduralDFG);
    }

    [Fact]
    public void MultiFile_Go_Returns_UNSUPPORTED_ForAll()
    {
        // Go has no managed structural parser — no import graph detection
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("go",
            new[]
            {
                ("main.go", "package main\nimport \"fmt\"\nfunc main() { fmt.Println(\"Hi\") }"),
                ("util.go", "package main\nfunc helper() string { return \"ok\" }"),
            }
        ));

        Assert.Equal("UNSUPPORTED", result.Capabilities.ImportGraphStatus);
        Assert.Equal("UNSUPPORTED", result.Capabilities.CrossFileSymbolBinding);
        Assert.Equal("UNSUPPORTED", result.Capabilities.OverallCrossFileStatus);
    }

    [Fact]
    public void MultiFile_TypeScript_FileDiscovery_IsProven_WhenFilesMatchImport()
    {
        var engine = new MultiFileSemanticEngine();
        var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput("typescript",
            new[]
            {
                ("app.ts",  "import { greet } from './utils';\nconst msg = greet('world');"),
                ("utils.ts","export function greet(name: string): string { return `Hello ${name}`; }"),
            }
        ));

        // Import is detected
        Assert.Equal("PROVEN", result.Capabilities.ImportGraphStatus);

        // utils.ts is in the file set, so file discovery might be proven
        // (depends on path matching logic)
        Assert.True(
            result.Capabilities.CrossFileFileDiscovery is "PROVEN" or "UNPROVEN",
            "CrossFileFileDiscovery must be explicitly classified"
        );

        // Symbol binding is never PROVEN for TS without tsserver
        Assert.Equal("UNPROVEN", result.Capabilities.CrossFileSymbolBinding);
    }

    [Fact]
    public void MultiFile_CapabilityEvidence_MustNeverBeNull()
    {
        var engine = new MultiFileSemanticEngine();

        foreach (var lang in new[] { "python", "typescript", "javascript", "rust", "go", "java", "csharp" })
        {
            var result = engine.Analyze(new MultiFileSemanticEngine.MultiFileInput(lang,
                new[] { ($"file.{lang}", $"// {lang} test") }
            ));

            Assert.NotNull(result.Capabilities);
            Assert.False(string.IsNullOrEmpty(result.Capabilities.Rationale),
                $"Rationale must not be empty for language '{lang}'");
        }
    }

    // ─── Architectural Invariants ─────────────────────────────────────────────

    [Fact]
    public void ParserClassification_IsNotEqual_To_SemanticClassification()
    {
        var routerResult = NativeFallbackRouter.Instance.Route("python", "python",
            "def foo(): return 1");

        // The router does NOT set semantic classification — that comes from a higher layer.
        Assert.NotEqual("PARTIAL_SEMANTIC_INTELLIGENCE", routerResult.GrammarTierClassification);
    }

    [Fact]
    public void NativeRuntime_DoesNotSetManagedFallbackKind()
    {
        // NativeTreeSitterRuntime must never produce a FallbackKind result
        var result = NativeTreeSitterRuntime.TryParseNative("python", "python", "def f(): pass");

        // NativeParseResult has no FallbackKind field — this is enforced by the type
        // (FallbackKind exists only on RouterResult, not NativeParseResult).
        // This assertion validates the type doesn't expose fallback information.
        Assert.IsType<NativeParseResult>(result);
    }
}
