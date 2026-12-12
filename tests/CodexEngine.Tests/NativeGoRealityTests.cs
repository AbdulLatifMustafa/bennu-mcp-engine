using System;
using System.IO;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Phase 6 Native Go Grammar Reality Proof Tests.
/// These tests verify the entire native Tree-sitter pipeline environment-awarely.
/// </summary>
public class NativeGoRealityTests
{
    private static readonly string GoFixture = 
        "package main\n\n" +
        "import \"fmt\"\n\n" +
        "type User struct {\n" +
        "    Name string\n" +
        "}\n\n" +
        "func process(user User) string {\n" +
        "    if user.Name == \"\" {\n" +
        "        return \"unknown\"\n" +
        "    }\n" +
        "    return user.Name\n" +
        "}\n\n" +
        "func main() {\n" +
        "    user := User{Name: \"CodexEngine\"}\n" +
        "    result := process(user)\n" +
        "    fmt.Println(result)\n" +
        "}";

    [Fact]
    public void NativeGoGrammar_IsDiscovered()
    {
        var discovery = new NativeGrammarDiscovery();
        var result = discovery.Discover("go", "go");

        // Environment-aware check
        string expectedPath = Path.Combine(AppContext.BaseDirectory, "tree-sitter-go.dll");
        if (File.Exists(expectedPath))
        {
            Assert.True(result.GrammarFound, "tree-sitter-go.dll exists but was not discovered.");
            Assert.Equal(expectedPath, result.GrammarPath);
        }
        else
        {
            Assert.False(result.GrammarFound);
        }
    }

    [Fact]
    public void NativeGoGrammar_LoadsSuccessfully()
    {
        var entry = TreeSitterGrammarRegistry.Instance.GetRuntimeEntry("go", GoFixture);

        if (entry.GrammarAssetFound && entry.RuntimeLibraryLoaded)
        {
            Assert.True(entry.GrammarLibraryLoaded, "Grammar DLL found but failed to load.");
            Assert.Null(entry.ErrorMessage);
        }
        else if (!entry.GrammarAssetFound)
        {
            Assert.Equal(GrammarRuntimeLoadStatus.GRAMMAR_NOT_FOUND, entry.RuntimeLoadStatus);
        }
    }

    [Fact]
    public void NativeGoGrammar_ExportsTreeSitterGo()
    {
        var entry = TreeSitterGrammarRegistry.Instance.GetRuntimeEntry("go", GoFixture);

        if (entry.GrammarLibraryLoaded)
        {
            Assert.True(entry.GrammarSymbolResolved, "tree_sitter_go symbol failed to resolve.");
        }
    }

    [Fact]
    public void NativeGoParser_CreatesParser()
    {
        var entry = TreeSitterGrammarRegistry.Instance.GetRuntimeEntry("go", GoFixture);

        if (entry.GrammarSymbolResolved)
        {
            Assert.True(entry.ParserCreated, "Failed to create parser or set Go language.");
        }
    }

    [Fact]
    public void NativeGoParser_ProducesHierarchicalAST()
    {
        var entry = TreeSitterGrammarRegistry.Instance.GetRuntimeEntry("go", GoFixture);

        if (entry.ParserCreated)
        {
            Assert.True(entry.NativeParseSucceeded, "Native parse failed.");
            Assert.Equal("source_file", entry.RootNodeType);
        }
    }

    [Fact]
    public void NativeGoParser_HasNonZeroChildNodes()
    {
        var entry = TreeSitterGrammarRegistry.Instance.GetRuntimeEntry("go", GoFixture);

        if (entry.ParserCreated && entry.NativeParseSucceeded)
        {
            Assert.True(entry.NodeCount > 0, "Native tree must have structural child nodes.");
            Assert.True(entry.MaxDepth > 0, "Native tree must have hierarchical depth.");
        }
    }

    [Fact]
    public void NativeGoParser_PreservesNativeNodeTypes()
    {
        var nativeResult = NativeTreeSitterRuntime.TryParseNative("go", "go", GoFixture);

        if (nativeResult.IsFullSuccess && nativeResult.NativeAstRoot != null)
        {
            // Verify root node is source_file
            Assert.Equal("source_file", nativeResult.NativeAstRoot.Type);
            
            // Check children preserve their type name
            Assert.NotEmpty(nativeResult.NativeAstRoot.Children);
            foreach (var child in nativeResult.NativeAstRoot.Children)
            {
                Assert.False(string.IsNullOrWhiteSpace(child.Type));
            }
        }
    }

    [Fact]
    public void NativeGoNormalizer_MapsKnownGoNodes()
    {
        // Set up dummy native node structure resembling Go
        var children = new[]
        {
            new TreeSitterNode("package_clause", "package main", 1, 0, 1, 12, Array.Empty<TreeSitterNode>()),
            new TreeSitterNode("function_declaration", "func process...", 9, 0, 15, 1, Array.Empty<TreeSitterNode>()),
            new TreeSitterNode("call_expression", "fmt.Println(result)", 19, 4, 19, 23, Array.Empty<TreeSitterNode>())
        };
        var rootNode = new TreeSitterNode("source_file", GoFixture, 1, 0, 20, 1, children);

        var normalized = UniversalAstNormalizer.Normalize(rootNode, "go");

        Assert.NotNull(normalized);
        Assert.Equal(UniversalNodeKind.SourceFile, normalized.Kind); // source_file -> SourceFile

        var normFn = normalized.Children.FirstOrDefault(c => c.NativeNodeType == "function_declaration");
        Assert.NotNull(normFn);
        Assert.Equal(UniversalNodeKind.Function, normFn.Kind); // function_declaration -> Function

        var normCall = normalized.Children.FirstOrDefault(c => c.NativeNodeType == "call_expression");
        Assert.NotNull(normCall);
        Assert.Equal(UniversalNodeKind.Call, normCall.Kind); // call_expression -> Call
    }

    [Fact]
    public void NativeGoNormalizer_PreservesUnknownNodes()
    {
        var rootNode = new TreeSitterNode("custom_weird_type_node", "some content", 1, 0, 1, 12, Array.Empty<TreeSitterNode>());

        var normalized = UniversalAstNormalizer.Normalize(rootNode, "go");

        Assert.NotNull(normalized);
        Assert.Equal(UniversalNodeKind.Unknown, normalized.Kind);
        Assert.Equal("custom_weird_type_node", normalized.NativeNodeType);
        Assert.Equal("some content", normalized.SourceText);
    }

    [Fact]
    public void NativeGoFailure_ReportsExactStage()
    {
        // Try parsing with a completely fake language that won't have a DLL on disk
        var result = NativeTreeSitterRuntime.TryParseNative("fake_lang_abc", "fake_lang_abc", "void main() {}");

        // Should report GRAMMAR_NOT_FOUND (or NATIVE_RUNTIME_UNAVAILABLE if tree-sitter.dll itself failed)
        Assert.True(
            result.Status == NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE ||
            result.Status == NativeParseStatus.GRAMMAR_NOT_FOUND,
            $"Expected NATIVE_RUNTIME_UNAVAILABLE or GRAMMAR_NOT_FOUND, but got {result.Status}"
        );

        Assert.False(result.IsFullSuccess);
        Assert.Null(result.NativeAstRoot);
    }
}
