using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace CodexEngine.Parser;

/// <summary>
/// Real Native Tree-sitter Runtime via P/Invoke.
///
/// ARCHITECTURAL RULE: This class does NO fallback.
/// It only attempts native execution and returns a NativeParseResult
/// with precise status at every stage of the loading chain:
///
///   NATIVE_RUNTIME_UNAVAILABLE
///       → GRAMMAR_NOT_FOUND
///       → GRAMMAR_LOAD_FAILED
///       → LANGUAGE_SYMBOL_NOT_FOUND
///       → PARSER_CREATION_FAILED
///       → NATIVE_PARSE_FAILED
///       → NATIVE_AST_VERIFIED | NATIVE_AST_FLAT
///
public static class NativeTreeSitterRuntime
{
    private delegate IntPtr GetLanguageDelegate();

    private const string TsLib = "tree-sitter";

    [DllImport(TsLib, EntryPoint = "ts_parser_new",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_parser_new();

    [DllImport(TsLib, EntryPoint = "ts_parser_delete",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern void ts_parser_delete(IntPtr parser);

    [DllImport(TsLib, EntryPoint = "ts_parser_set_language",
        CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool ts_parser_set_language(IntPtr parser, IntPtr language);

    [DllImport(TsLib, EntryPoint = "ts_parser_parse_string",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_parser_parse_string(
        IntPtr parser, IntPtr oldTree, byte[] source, uint length);

    [DllImport(TsLib, EntryPoint = "ts_tree_delete",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern void ts_tree_delete(IntPtr tree);

    [DllImport(TsLib, EntryPoint = "ts_tree_root_node",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern TsNode ts_tree_root_node(IntPtr tree);

    [DllImport(TsLib, EntryPoint = "ts_node_type",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_node_type(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_child_count",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern uint ts_node_child_count(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_child",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern TsNode ts_node_child(in TsNode node, uint index);

    [DllImport(TsLib, EntryPoint = "ts_node_start_point",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern TsPoint ts_node_start_point(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_end_point",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern TsPoint ts_node_end_point(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_start_byte",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern uint ts_node_start_byte(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_end_byte",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern uint ts_node_end_byte(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_is_null",
        CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool ts_node_is_null(in TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_node_is_named",
        CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool ts_node_is_named(in TsNode node);

    // ─── Tree-sitter ABI Structs ──────────────────────────────────────────────
    // TSNode is a value type in tree-sitter: { context[4], id, tree }
    // It must be marshalled as a struct to preserve identity across P/Invoke calls.

    [StructLayout(LayoutKind.Sequential)]
    private struct TsNode
    {
        public uint Context0, Context1, Context2, Context3;
        public IntPtr Id;
        public IntPtr Tree;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TsPoint
    {
        public uint Row;
        public uint Column;
    }

    // ─── Runtime Load State ───────────────────────────────────────────────────

    private static readonly bool _runtimeAvailable;
    private static readonly string? _runtimeError;
    private static readonly string _runtimePath;

    static NativeTreeSitterRuntime()
    {
        string libName = RuntimeInformation.IsOSPlatform(OSPlatform.Windows)
            ? "tree-sitter.dll"
            : "libtree-sitter.so";

        var candidatePaths = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, libName),
            Path.Combine(AppContext.BaseDirectory, "lib", libName),
            Path.Combine(Environment.CurrentDirectory, libName),
            Path.Combine(Environment.CurrentDirectory, "lib", libName)
        };

        var di = new DirectoryInfo(AppContext.BaseDirectory);
        while (di != null)
        {
            candidatePaths.Add(Path.Combine(di.FullName, libName));
            candidatePaths.Add(Path.Combine(di.FullName, "lib", libName));
            if (di.GetFiles("*.sln").Length > 0 || di.GetDirectories(".git").Length > 0)
                break;
            di = di.Parent!;
        }

        string resolvedPath = libName;
        bool loaded = false;

        foreach (var path in candidatePaths.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                if (File.Exists(path) && NativeLibrary.TryLoad(path, out _))
                {
                    resolvedPath = path;
                    loaded = true;
                    break;
                }
            }
            catch { }
        }

        if (!loaded)
        {
            try
            {
                if (NativeLibrary.TryLoad(libName, out _))
                {
                    resolvedPath = libName;
                    loaded = true;
                }
            }
            catch (Exception ex)
            {
                _runtimeError = ex.Message;
            }
        }

        _runtimePath = resolvedPath;
        _runtimeAvailable = loaded;
        if (!loaded && _runtimeError == null)
        {
            _runtimeError = $"NativeLibrary.TryLoad failed for '{libName}' in all candidate directories.";
        }
    }

    public static bool RuntimeAvailable => _runtimeAvailable;
    public static string RuntimePath => _runtimePath;
    public static string? RuntimeError => _runtimeError;

    // ─── Main Entry Point ─────────────────────────────────────────────────────

    /// <summary>
    /// Attempt native Tree-sitter parsing for a language.
    ///
    /// Returns a NativeParseResult with full status chain evidence.
    /// NEVER falls back to managed parsing — that is the caller's responsibility.
    /// </summary>
    public static NativeParseResult TryParseNative(
        string languageId,
        string grammarName,
        string sourceCode,
        NativeGrammarDiscovery? discovery = null)
    {
        // ── Stage 1: Verify runtime is loaded ─────────────────────────────
        if (!_runtimeAvailable)
        {
            return FailResult(languageId, grammarName,
                NativeParseStatus.NATIVE_RUNTIME_UNAVAILABLE,
                $"tree-sitter runtime not available: {_runtimeError}");
        }

        // ── Stage 2: Grammar Asset Discovery ──────────────────────────────
        var disc = discovery ?? NativeGrammarDiscovery.Instance;
        var discovered = disc.Discover(languageId, grammarName);

        if (!discovered.GrammarFound)
        {
            return FailResult(languageId, grammarName,
                NativeParseStatus.GRAMMAR_NOT_FOUND,
                $"No grammar asset found for '{languageId}' (grammar='{grammarName}'). " +
                $"Searched: {string.Join(", ", disc.GetSearchDirectories())}");
        }

        string grammarPath = discovered.GrammarPath!;
        string symbolName  = discovered.SymbolName;

        // ── Stage 3: Load Grammar DLL ─────────────────────────────────────
        IntPtr grammarHandle = IntPtr.Zero;
        string? dllLoadError = null;
        try
        {
            if (!NativeLibrary.TryLoad(grammarPath, out grammarHandle))
                dllLoadError = $"NativeLibrary.TryLoad('{grammarPath}') returned false.";
        }
        catch (Exception ex)
        {
            dllLoadError = $"Exception loading grammar DLL: {ex.Message}";
        }

        if (grammarHandle == IntPtr.Zero || dllLoadError != null)
        {
            return new NativeParseResult(
                LanguageId: languageId, GrammarName: grammarName,
                RuntimeLoaded: true,  RuntimePath: _runtimePath, RuntimeError: null,
                GrammarAssetFound: true, GrammarAssetPath: grammarPath,
                GrammarDllLoaded: false, GrammarDllError: dllLoadError,
                LanguageSymbolResolved: false, LanguageSymbolName: symbolName, LanguageSymbolError: null,
                ParserCreated: false, ParserCreationError: null,
                ParseExecuted: false, ParseExecutionError: null,
                AstProduced: false, RootNodeType: "null", ChildNodeCount: 0, MaxAstDepth: 0, NativeAstRoot: null,
                Status: NativeParseStatus.GRAMMAR_LOAD_FAILED,
                StatusRationale: dllLoadError ?? "Grammar DLL load failed."
            );
        }

        // ── Stage 4: Resolve Language Symbol (ABI validation) ─────────────
        // e.g. tree_sitter_python, tree_sitter_go, tree_sitter_c_sharp …
        IntPtr languagePtr = IntPtr.Zero;
        string? symbolError = null;
        try
        {
            if (NativeLibrary.TryGetExport(grammarHandle, symbolName, out IntPtr symAddr))
            {
                // The symbol is a function returning TSLanguage* — call it via function pointer
                var langFunc = Marshal.GetDelegateForFunctionPointer<GetLanguageDelegate>(symAddr);
                languagePtr = langFunc();
                if (languagePtr == IntPtr.Zero)
                    symbolError = $"Symbol '{symbolName}' returned null TSLanguage*.";
            }
            else
            {
                symbolError = $"Symbol '{symbolName}' not exported from '{grammarPath}'.";
            }
        }
        catch (Exception ex)
        {
            symbolError = $"Exception resolving symbol '{symbolName}': {ex.Message}";
        }

        if (languagePtr == IntPtr.Zero || symbolError != null)
        {
            NativeLibrary.Free(grammarHandle);
            return new NativeParseResult(
                LanguageId: languageId, GrammarName: grammarName,
                RuntimeLoaded: true,  RuntimePath: _runtimePath, RuntimeError: null,
                GrammarAssetFound: true, GrammarAssetPath: grammarPath,
                GrammarDllLoaded: true, GrammarDllError: null,
                LanguageSymbolResolved: false, LanguageSymbolName: symbolName, LanguageSymbolError: symbolError,
                ParserCreated: false, ParserCreationError: null,
                ParseExecuted: false, ParseExecutionError: null,
                AstProduced: false, RootNodeType: "null", ChildNodeCount: 0, MaxAstDepth: 0, NativeAstRoot: null,
                Status: NativeParseStatus.LANGUAGE_SYMBOL_NOT_FOUND,
                StatusRationale: symbolError ?? "Language symbol not found."
            );
        }

        // ── Stage 5: Create Parser and Set Language ────────────────────────
        IntPtr parser = IntPtr.Zero;
        string? parserError = null;
        try
        {
            parser = ts_parser_new();
            if (parser == IntPtr.Zero)
            {
                parserError = "ts_parser_new() returned null.";
            }
            else if (!ts_parser_set_language(parser, languagePtr))
            {
                parserError = $"ts_parser_set_language() returned false — ABI version mismatch likely.";
                ts_parser_delete(parser);
                parser = IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            parserError = $"Exception in parser creation: {ex.Message}";
            if (parser != IntPtr.Zero) { try { ts_parser_delete(parser); } catch { } }
            parser = IntPtr.Zero;
        }

        if (parser == IntPtr.Zero || parserError != null)
        {
            NativeLibrary.Free(grammarHandle);
            return new NativeParseResult(
                LanguageId: languageId, GrammarName: grammarName,
                RuntimeLoaded: true,  RuntimePath: _runtimePath, RuntimeError: null,
                GrammarAssetFound: true, GrammarAssetPath: grammarPath,
                GrammarDllLoaded: true, GrammarDllError: null,
                LanguageSymbolResolved: true, LanguageSymbolName: symbolName, LanguageSymbolError: null,
                ParserCreated: false, ParserCreationError: parserError,
                ParseExecuted: false, ParseExecutionError: null,
                AstProduced: false, RootNodeType: "null", ChildNodeCount: 0, MaxAstDepth: 0, NativeAstRoot: null,
                Status: NativeParseStatus.PARSER_CREATION_FAILED,
                StatusRationale: parserError ?? "Parser creation failed."
            );
        }

        // ── Stage 6: Parse Source Code ────────────────────────────────────
        IntPtr tree = IntPtr.Zero;
        string? parseError = null;
        TreeSitterNode? astRoot = null;
        string rootType = "null";
        int childCount = 0;
        int maxDepth = 0;

        try
        {
            byte[] sourceBytes = Encoding.UTF8.GetBytes(sourceCode);
            tree = ts_parser_parse_string(parser, IntPtr.Zero, sourceBytes, (uint)sourceBytes.Length);

            if (tree == IntPtr.Zero)
            {
                parseError = "ts_parser_parse_string() returned null.";
            }
            else
            {
                // ── Stage 7: Walk AST ──────────────────────────────────────
                TsNode root = ts_tree_root_node(tree);
                if (!ts_node_is_null(root))
                {
                    astRoot = WalkNativeNode(root, sourceBytes, depth: 0, maxDepth: 6);
                    rootType   = astRoot.Type;
                    childCount = astRoot.Children.Count;
                    maxDepth   = ComputeMaxDepth(astRoot, 0);
                }
                else
                {
                    parseError = "ts_tree_root_node() is null.";
                }
                ts_tree_delete(tree);
            }
        }
        catch (Exception ex)
        {
            parseError = $"Exception during parse: {ex.Message}";
        }
        finally
        {
            try { ts_parser_delete(parser); } catch { }
            try { NativeLibrary.Free(grammarHandle); } catch { }
        }

        if (parseError != null || astRoot == null)
        {
            return new NativeParseResult(
                LanguageId: languageId, GrammarName: grammarName,
                RuntimeLoaded: true,  RuntimePath: _runtimePath, RuntimeError: null,
                GrammarAssetFound: true, GrammarAssetPath: grammarPath,
                GrammarDllLoaded: true, GrammarDllError: null,
                LanguageSymbolResolved: true, LanguageSymbolName: symbolName, LanguageSymbolError: null,
                ParserCreated: true, ParserCreationError: null,
                ParseExecuted: true, ParseExecutionError: parseError,
                AstProduced: false, RootNodeType: rootType, ChildNodeCount: 0, MaxAstDepth: 0, NativeAstRoot: null,
                Status: NativeParseStatus.NATIVE_PARSE_FAILED,
                StatusRationale: parseError ?? "Native parse failed."
            );
        }

        // ── Success: classify AST quality ─────────────────────────────────
        NativeParseStatus finalStatus = childCount > 0
            ? NativeParseStatus.NATIVE_AST_VERIFIED
            : NativeParseStatus.NATIVE_AST_FLAT;

        return new NativeParseResult(
            LanguageId: languageId, GrammarName: grammarName,
            RuntimeLoaded: true,  RuntimePath: _runtimePath, RuntimeError: null,
            GrammarAssetFound: true, GrammarAssetPath: grammarPath,
            GrammarDllLoaded: true, GrammarDllError: null,
            LanguageSymbolResolved: true, LanguageSymbolName: symbolName, LanguageSymbolError: null,
            ParserCreated: true, ParserCreationError: null,
            ParseExecuted: true, ParseExecutionError: null,
            AstProduced: true, RootNodeType: rootType, ChildNodeCount: childCount, MaxAstDepth: maxDepth,
            NativeAstRoot: astRoot,
            Status: finalStatus,
            StatusRationale: finalStatus == NativeParseStatus.NATIVE_AST_VERIFIED
                ? $"Native parse succeeded: root='{rootType}', children={childCount}, maxDepth={maxDepth}"
                : $"Native parse produced flat root '{rootType}' with 0 children."
        );
    }

    // ─── AST Walker ───────────────────────────────────────────────────────────

    private static TreeSitterNode WalkNativeNode(TsNode node, byte[] sourceBytes, int depth, int maxDepth)
    {
        TsPoint start = ts_node_start_point(node);
        TsPoint end   = ts_node_end_point(node);

        // Extract source text for this node
        uint startByte = ts_node_start_byte(node);
        uint endByte   = ts_node_end_byte(node);
        string nodeText = "";
        try
        {
            int len = (int)Math.Min(endByte - startByte, 512);
            if (len > 0 && startByte < sourceBytes.Length)
                nodeText = Encoding.UTF8.GetString(sourceBytes, (int)startByte,
                    Math.Min(len, sourceBytes.Length - (int)startByte));
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[AST Walk] Failed to extract node text: {ex.Message}");
        }

        string nodeType = "unknown";
        try
        {
            IntPtr typePtr = ts_node_type(node);
            nodeType = typePtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(typePtr) ?? "unknown" : "unknown";
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[AST Walk] Failed to read node type: {ex.Message}");
        }

        var children = new System.Collections.Generic.List<TreeSitterNode>();

        if (depth < maxDepth)
        {
            uint childCount = 0;
            try { childCount = ts_node_child_count(node); }
            catch (Exception ex) { Core.EngineLogStream.Log($"[AST Walk] Failed to get child count: {ex.Message}"); }

            for (uint i = 0; i < childCount; i++)
            {
                try
                {
                    TsNode child = ts_node_child(node, i);
                    if (!ts_node_is_null(child))
                        children.Add(WalkNativeNode(child, sourceBytes, depth + 1, maxDepth));
                }
                catch (Exception ex)
                {
                    Core.EngineLogStream.Log($"[AST Walk] Failed to walk child {i}: {ex.Message}");
                }
            }
        }

        return new TreeSitterNode(
            nodeType,
            nodeText,
            (int)start.Row + 1,
            (int)start.Column,
            (int)end.Row + 1,
            (int)end.Column,
            children.AsReadOnly()
        );
    }

    private static int ComputeMaxDepth(TreeSitterNode node, int depth)
    {
        if (node.Children.Count == 0) return depth;
        int max = depth;
        foreach (var child in node.Children)
            max = Math.Max(max, ComputeMaxDepth(child, depth + 1));
        return max;
    }

    // ─── Query API (ts_query) ──────────────────────────────────────────────────

    public record QueryMatch(
        string CaptureName,
        string Text,
        int StartLine,
        int StartColumn,
        int EndLine,
        int EndColumn,
        uint PatternIndex
    );

    private enum TsQueryError
    {
        None = 0,
        Syntax = 1,
        NodeType = 2,
        Field = 3,
        Capture = 4,
        Structure = 5,
        Language = 6,
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TsQueryMatch
    {
        public uint Id;
        public ushort PatternIndex;
        public ushort CaptureCount;
        public IntPtr Captures;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TsQueryCapture
    {
        public TsNode Node;
        public uint Index;
    }

    [DllImport(TsLib, EntryPoint = "ts_query_new",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_query_new(IntPtr language, byte[] source, uint source_len,
        out uint error_offset, out TsQueryError error_type);

    [DllImport(TsLib, EntryPoint = "ts_query_delete",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern void ts_query_delete(IntPtr query);

    [DllImport(TsLib, EntryPoint = "ts_query_capture_count",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern uint ts_query_capture_count(IntPtr query);

    [DllImport(TsLib, EntryPoint = "ts_query_capture_name_for_id",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_query_capture_name_for_id(IntPtr query, uint id, out uint length);

    [DllImport(TsLib, EntryPoint = "ts_query_cursor_new",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr ts_query_cursor_new();

    [DllImport(TsLib, EntryPoint = "ts_query_cursor_delete",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern void ts_query_cursor_delete(IntPtr cursor);

    [DllImport(TsLib, EntryPoint = "ts_query_cursor_exec",
        CallingConvention = CallingConvention.Cdecl)]
    private static extern void ts_query_cursor_exec(IntPtr cursor, IntPtr query, TsNode node);

    [DllImport(TsLib, EntryPoint = "ts_query_cursor_next_match",
        CallingConvention = CallingConvention.Cdecl)]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool ts_query_cursor_next_match(IntPtr cursor, out TsQueryMatch match);

    public static List<QueryMatch> ExecuteQuery(string languageId, string grammarName, string sourceCode, string queryPattern)
    {
        var results = new List<QueryMatch>();
        if (!_runtimeAvailable) return results;

        var disc = NativeGrammarDiscovery.Instance;
        var discovered = disc.Discover(languageId, grammarName);
        if (!discovered.GrammarFound) return results;

        if (!NativeLibrary.TryLoad(discovered.GrammarPath!, out IntPtr grammarHandle))
            return results;

        try
        {
            if (!NativeLibrary.TryGetExport(grammarHandle, discovered.SymbolName, out IntPtr symAddr))
                return results;

            var langFunc = Marshal.GetDelegateForFunctionPointer<GetLanguageDelegate>(symAddr);
            IntPtr languagePtr = langFunc();
            if (languagePtr == IntPtr.Zero) return results;

            IntPtr parser = ts_parser_new();
            if (parser == IntPtr.Zero) return results;

            try
            {
                if (!ts_parser_set_language(parser, languagePtr)) return results;

                byte[] sourceBytes = Encoding.UTF8.GetBytes(sourceCode);
                IntPtr tree = ts_parser_parse_string(parser, IntPtr.Zero, sourceBytes, (uint)sourceBytes.Length);
                if (tree == IntPtr.Zero) return results;

                try
                {
                    TsNode root = ts_tree_root_node(tree);
                    if (ts_node_is_null(root)) return results;

                    byte[] patternBytes = Encoding.UTF8.GetBytes(queryPattern);
                    IntPtr query = ts_query_new(languagePtr, patternBytes, (uint)patternBytes.Length,
                        out uint errOff, out TsQueryError errType);
                    if (query == IntPtr.Zero) return results;

                    try
                    {
                        uint captureCount = ts_query_capture_count(query);
                        IntPtr cursor = ts_query_cursor_new();
                        if (cursor == IntPtr.Zero) return results;

                        try
                        {
                            ts_query_cursor_exec(cursor, query, root);

                            int captureSize = Marshal.SizeOf<TsQueryCapture>();
                            while (ts_query_cursor_next_match(cursor, out TsQueryMatch match))
                            {
                                for (int i = 0; i < match.CaptureCount; i++)
                                {
                                    IntPtr captPtr = IntPtr.Add(match.Captures, i * captureSize);
                                    TsQueryCapture capture = Marshal.PtrToStructure<TsQueryCapture>(captPtr);

                                    IntPtr namePtr = ts_query_capture_name_for_id(query, capture.Index, out uint nameLen);
                                    string captureName = namePtr != IntPtr.Zero
                                        ? Marshal.PtrToStringAnsi(namePtr, (int)nameLen) ?? ""
                                        : "";

                                    TsPoint start = ts_node_start_point(capture.Node);
                                    TsPoint end = ts_node_end_point(capture.Node);
                                    uint startByte = ts_node_start_byte(capture.Node);
                                    uint endByte = ts_node_end_byte(capture.Node);

                                    string text = "";
                                    int len = (int)Math.Min(endByte - startByte, 512);
                                    if (len > 0 && startByte < sourceBytes.Length)
                                        text = Encoding.UTF8.GetString(sourceBytes, (int)startByte,
                                            Math.Min(len, sourceBytes.Length - (int)startByte));

                                    results.Add(new QueryMatch(
                                        captureName, text,
                                        (int)start.Row + 1, (int)start.Column,
                                        (int)end.Row + 1, (int)end.Column,
                                        match.PatternIndex
                                    ));
                                }
                            }
                        }
                        finally { ts_query_cursor_delete(cursor); }
                    }
                    finally { ts_query_delete(query); }
                }
                finally { ts_tree_delete(tree); }
            }
            finally { ts_parser_delete(parser); }
        }
        finally { NativeLibrary.Free(grammarHandle); }
        return results;
    }

    private static NativeParseResult FailResult(
        string langId, string grammarName, NativeParseStatus status, string rationale)
        => new NativeParseResult(
            LanguageId: langId, GrammarName: grammarName,
            RuntimeLoaded: _runtimeAvailable, RuntimePath: _runtimePath, RuntimeError: _runtimeError,
            GrammarAssetFound: false, GrammarAssetPath: null,
            GrammarDllLoaded: false, GrammarDllError: null,
            LanguageSymbolResolved: false, LanguageSymbolName: "", LanguageSymbolError: null,
            ParserCreated: false, ParserCreationError: null,
            ParseExecuted: false, ParseExecutionError: null,
            AstProduced: false, RootNodeType: "null", ChildNodeCount: 0, MaxAstDepth: 0, NativeAstRoot: null,
            Status: status,
            StatusRationale: rationale
        );
}
