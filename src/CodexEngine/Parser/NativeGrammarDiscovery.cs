using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;

namespace CodexEngine.Parser;

/// <summary>
/// Discovers grammar asset files on disk using a deterministic multi-directory search.
///
/// Does NOT assume that finding a DLL means the grammar works.
/// Grammar asset discovery is stage 2 of the native loading chain.
/// ABI validation (stage 4: symbol resolution) is handled by NativeTreeSitterRuntime.
/// </summary>
public class NativeGrammarDiscovery
{
    private static readonly Lazy<NativeGrammarDiscovery> _instance = new(() => new NativeGrammarDiscovery());
    public static NativeGrammarDiscovery Instance => _instance.Value;

    private readonly IReadOnlyList<string> _searchDirectories;
    private readonly bool _isWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows);

    public NativeGrammarDiscovery(IEnumerable<string>? extraSearchDirs = null)
    {
        var dirs = new List<string>
        {
            AppContext.BaseDirectory,
            Environment.CurrentDirectory,
        };

        // Search subdirectories of CWD (conventional grammar asset directories)
        string cwd = Environment.CurrentDirectory;
        dirs.Add(Path.Combine(cwd, "grammars"));
        dirs.Add(Path.Combine(cwd, "native"));
        dirs.Add(Path.Combine(cwd, "lib"));
        dirs.Add(Path.Combine(cwd, "tree-sitter-grammars"));

        // Search up to workspace root from binary location
        var di = new DirectoryInfo(AppContext.BaseDirectory);
        while (di != null)
        {
            dirs.Add(Path.Combine(di.FullName, "grammars"));
            dirs.Add(Path.Combine(di.FullName, "native"));
            dirs.Add(Path.Combine(di.FullName, "lib"));
            dirs.Add(Path.Combine(di.FullName, "tree-sitter-grammars"));

            if (di.GetFiles("*.sln").Length > 0 || di.GetDirectories(".git").Length > 0)
                break;
            di = di.Parent!;
        }

        if (extraSearchDirs != null)
            dirs.AddRange(extraSearchDirs);

        _searchDirectories = dirs.AsReadOnly();
    }

    /// <summary>
    /// Discover grammar asset for a specific language.
    /// 
    /// Naming convention candidates tried (in order):
    ///   Windows: tree-sitter-{grammarName}.dll, {grammarName}.dll, tree-sitter-{langId}.dll
    ///   Linux:   libtree-sitter-{grammarName}.so, libtree-sitter-{langId}.so
    /// 
    /// Finding a file returns GrammarFound = true, but does NOT validate the ABI.
    /// </summary>
    public GrammarDiscoveryResult Discover(string languageId, string grammarName)
    {
        // Build candidate filenames for this language
        var candidates = BuildCandidates(languageId, grammarName);

        foreach (var dir in _searchDirectories)
        {
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) continue;

            foreach (var candidate in candidates)
            {
                string fullPath = Path.Combine(dir, candidate);
                if (File.Exists(fullPath))
                {
                    string symbolName = BuildExpectedSymbolName(grammarName);
                    return new GrammarDiscoveryResult(
                        LanguageId: languageId,
                        GrammarName: grammarName,
                        GrammarExpected: true,
                        GrammarFound: true,
                        GrammarPath: fullPath,
                        LoadAttempted: false,    // ABI load happens in NativeTreeSitterRuntime
                        LoadSucceeded: false,
                        LoadError: null,
                        SymbolResolved: false,
                        SymbolName: symbolName,
                        ParserCreated: false,
                        ParseExecuted: false,
                        AstProduced: false,
                        AstSummary: "Not yet loaded",
                        Status: NativeParseStatus.GRAMMAR_NOT_FOUND  // Will be updated by runtime
                    );
                }
            }
        }

        return new GrammarDiscoveryResult(
            LanguageId: languageId,
            GrammarName: grammarName,
            GrammarExpected: true,
            GrammarFound: false,
            GrammarPath: null,
            LoadAttempted: false,
            LoadSucceeded: false,
            LoadError: null,
            SymbolResolved: false,
            SymbolName: BuildExpectedSymbolName(grammarName),
            ParserCreated: false,
            ParseExecuted: false,
            AstProduced: false,
            AstSummary: "Grammar asset not found in any search directory",
            Status: NativeParseStatus.GRAMMAR_NOT_FOUND
        );
    }

    /// <summary>
    /// Returns the canonical exported symbol name for a grammar.
    /// Convention: tree_sitter_{grammarName} with hyphens replaced by underscores.
    /// e.g. grammarName="c_sharp" → "tree_sitter_c_sharp"
    ///      grammarName="commonlisp" → "tree_sitter_commonlisp"
    /// </summary>
    public static string BuildExpectedSymbolName(string grammarName)
        => $"tree_sitter_{grammarName.Replace('-', '_')}";

    private IReadOnlyList<string> BuildCandidates(string languageId, string grammarName)
    {
        string hyphenGrammar = grammarName.Replace('_', '-');
        string hyphenLang    = languageId.Replace('_', '-');

        return _isWindows
            ? new[]
            {
                $"tree-sitter-{hyphenGrammar}.dll",
                $"tree-sitter-{hyphenLang}.dll",
                $"{grammarName}.dll",
                $"{languageId}.dll",
            }
            : new[]
            {
                $"libtree-sitter-{hyphenGrammar}.so",
                $"libtree-sitter-{hyphenLang}.so",
                $"libtree-sitter-{hyphenGrammar}.dylib",
                $"libtree-sitter-{hyphenLang}.dylib",
            };
    }

    /// <summary>Returns search directories for diagnostic reporting.</summary>
    public IReadOnlyList<string> GetSearchDirectories() => _searchDirectories;
}
