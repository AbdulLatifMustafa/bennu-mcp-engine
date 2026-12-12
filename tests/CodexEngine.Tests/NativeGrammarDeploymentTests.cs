using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class NativeGrammarDeploymentTests
{
    [Fact]
    public void Test_MissingGrammarAsset_ReportsGrammarNotFound()
    {
        // Request a grammar that does not exist
        var result = NativeTreeSitterRuntime.TryParseNative("non_existent_lang", "non_existent_lang", "void main() {}");

        Assert.False(result.IsFullSuccess);
        Assert.True(
            result.Status == NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE ||
            result.Status == NativeParseStatus.GRAMMAR_NOT_FOUND,
            $"Expected NATIVE_RUNTIME_UNAVAILABLE or GRAMMAR_NOT_FOUND, got {result.Status}"
        );
    }

    [Fact]
    public void Test_InvalidDll_ReportsGrammarLoadFailed()
    {
        // Write a dummy file that is invalid as a DLL
        string tempDir = Path.Combine(AppContext.BaseDirectory, "temp_grammars");
        Directory.CreateDirectory(tempDir);
        string dummyDllPath = Path.Combine(tempDir, "tree-sitter-invalidlang.dll");
        File.WriteAllText(dummyDllPath, "This is not a DLL file content");

        try
        {
            // Set up a custom discovery that includes our temp directory
            var discovery = new NativeGrammarDiscovery(new[] { tempDir });
            var result = NativeTreeSitterRuntime.TryParseNative("invalidlang", "invalidlang", "void main() {}", discovery);

            Assert.False(result.IsFullSuccess);
            Assert.True(
                result.Status == NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE ||
                result.Status == NativeParseStatus.GRAMMAR_LOAD_FAILED,
                $"Expected NATIVE_RUNTIME_UNAVAILABLE or GRAMMAR_LOAD_FAILED, got {result.Status}"
            );
        }
        finally
        {
            if (File.Exists(dummyDllPath))
            {
                try { File.Delete(dummyDllPath); } catch { }
            }
        }
    }

    [Fact]
    public void Test_MissingExportSymbol_ReportsSymbolNotFound()
    {
        // tree-sitter.dll itself is a valid library, but it does NOT export tree_sitter_go!
        // So we copy/rename tree-sitter.dll to tree-sitter-missingexport.dll.
        // It will load successfully but fail to resolve tree_sitter_missingexport().
        string baseDir = AppContext.BaseDirectory;
        string srcDll = Path.Combine(baseDir, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "tree-sitter.dll" : "libtree-sitter.so");
        if (!File.Exists(srcDll)) return; // Skip if tree-sitter core DLL is not present in local test directory

        string targetDll = Path.Combine(baseDir, RuntimeInformation.IsOSPlatform(OSPlatform.Windows) ? "tree-sitter-missingexport.dll" : "libtree-sitter-missingexport.so");
        File.Copy(srcDll, targetDll, true);

        try
        {
            var result = NativeTreeSitterRuntime.TryParseNative("missingexport", "missingexport", "void main() {}");

            Assert.False(result.IsFullSuccess);
            Assert.True(
                result.Status == NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE ||
                result.Status == NativeParseStatus.LANGUAGE_SYMBOL_NOT_FOUND,
                $"Expected NATIVE_RUNTIME_UNAVAILABLE or LANGUAGE_SYMBOL_NOT_FOUND, got {result.Status}"
            );
        }
        finally
        {
            if (File.Exists(targetDll))
            {
                try { File.Delete(targetDll); } catch { }
            }
        }
    }

    [Fact]
    public void Test_ProvenancePreserved()
    {
        var node = new TreeSitterNode("function_declaration", "func foo() {}", 1, 0, 1, 13, Array.Empty<TreeSitterNode>());
        var normalized = UniversalAstNormalizer.Normalize(node, "go");

        Assert.NotNull(normalized);
        Assert.Equal("function_declaration", normalized.NativeNodeType);
        Assert.Equal(UniversalNodeKind.Function, normalized.Kind);
    }

    [Fact]
    public void Test_NoFalseSemanticPromotion()
    {
        // Go has a native grammar loaded, but its semantic capabilities must not be automatically promoted to DEEP.
        var registry = TreeSitterGrammarRegistry.Instance;
        var entry = registry.GetRuntimeEntry("go", "package main");

        // The semantic classification must NOT be DEEP_SEMANTIC_INTELLIGENCE.
        // It should either be STRUCTURAL_INTELLIGENCE or PARTIAL_SEMANTIC_INTELLIGENCE.
        Assert.NotEqual(GrammarCapabilityStatus.COMPILER_GRADE_SEMANTIC_INTELLIGENCE, entry.CapabilityStatus);
    }

    [Fact]
    public void Test_GetBinaryArchitecture_InvalidFile()
    {
        string tempFile = Path.GetTempFileName();
        File.WriteAllText(tempFile, "not a binary");
        try
        {
            string arch = NativeGrammarDeploymentManager.GetBinaryArchitecture(tempFile);
            Assert.Equal("Unknown", arch);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    [Fact]
    public void Test_GetBinaryArchitecture_SimulatedArchitectureMismatch()
    {
        // Create a dummy file with a PE header indicating an x86 machine type (0x014c)
        // on an x64 C# process to verify architecture mismatch validation.
        byte[] dummyPe = new byte[1024];
        dummyPe[0] = 0x4D; // M
        dummyPe[1] = 0x5A; // Z
        dummyPe[0x3C] = 0x80; // PE header offset
        dummyPe[0x80] = 0x50; // P
        dummyPe[0x81] = 0x45; // E
        dummyPe[0x84] = 0x4C; // Machine: 0x014c (x86)
        dummyPe[0x85] = 0x01;

        string tempFile = Path.GetTempFileName();
        File.WriteAllBytes(tempFile, dummyPe);
        try
        {
            string arch = NativeGrammarDeploymentManager.GetBinaryArchitecture(tempFile);
            Assert.Equal("X86", arch);
        }
        finally
        {
            File.Delete(tempFile);
        }
    }
}
