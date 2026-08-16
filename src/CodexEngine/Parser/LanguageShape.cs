using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public record LanguageShape(
    string LanguageId,
    HashSet<string> FunctionNodeTypes,
    HashSet<string> ClassNodeTypes,
    HashSet<string> CallNodeTypes,
    HashSet<string> VariableNodeTypes,
    HashSet<string> ScopeBoundaryTypes,
    HashSet<string> TypeAnnotationNodeTypes,
    HashSet<string> BranchNodeTypes,
    HashSet<string> LoopNodeTypes
);

public static class LanguageShapeInferer
{
    private static readonly Dictionary<string, LanguageShape> _cache = new();

    public static LanguageShape Infer(string languageId, TreeSitterNode root)
    {
        if (_cache.TryGetValue(languageId, out var cached))
            return cached;

        var functions = new HashSet<string>();
        var classes   = new HashSet<string>();
        var calls     = new HashSet<string>();
        var vars      = new HashSet<string>();
        var scopes    = new HashSet<string>();
        var types     = new HashSet<string>();
        var branches  = new HashSet<string>();
        var loops     = new HashSet<string>();

        CollectTypes(root, functions, classes, calls, vars, scopes, types, branches, loops);

        var shape = new LanguageShape(
            languageId,
            Normalize(functions, "function", "fn_", "func_", "def_", "sub_", "method", "constructor"),
            Normalize(classes,   "class", "struct", "interface", "trait", "record", "protocol", "enum", "union"),
            Normalize(calls,     "call", "invocation", "apply", "send", "dispatch"),
            Normalize(vars,      "variable", "let_", "const_", "val_", "var_", "parameter"),
            Normalize(scopes,    "block", "body", "program", "file", "declaration_list", "formal_parameters"),
            Normalize(types,     "type", "type_identifier", "predefined_type", "type_parameter", "type_specifier"),
            Normalize(branches,  "if", "switch", "case", "conditional", "ternary", "match"),
            Normalize(loops,     "while", "for", "each", "loop", "until", "do")
        );

        _cache[languageId] = shape;
        return shape;
    }

    private static void CollectTypes(
        TreeSitterNode node,
        HashSet<string> functions, HashSet<string> classes,
        HashSet<string> calls, HashSet<string> vars,
        HashSet<string> scopes, HashSet<string> types,
        HashSet<string> branches, HashSet<string> loops)
    {
        string t = node.Type;

        if (t.Contains("function") || t.Contains("method") || t.Contains("constructor") ||
            t.Contains("fn_") || t.Contains("func_") || t.Contains("def_") || t.Contains("sub_") ||
            t.Contains("proc_"))
            functions.Add(t);
        else if (t.Contains("class") || t.Contains("struct") || t.Contains("interface") ||
                 t.Contains("trait") || t.Contains("record") || t.Contains("protocol"))
            classes.Add(t);
        else if (t.Contains("call") || t.Contains("invocation") || t.Contains("apply") ||
                 t.Contains("send") || t.Contains("dispatch"))
            calls.Add(t);
        else if (t.Contains("variable") || t.Contains("let_") || t.Contains("const_") ||
                 t.Contains("val_") || t.Contains("var_") || t.Contains("parameter"))
            vars.Add(t);
        else if (t.Contains("block") || t.Contains("body") || t == "program" || t == "declaration_list" ||
                 t == "formal_parameters" || t == "statement_block")
            scopes.Add(t);
        else if (t.Contains("type") || t == "type_identifier" || t == "predefined_type" ||
                 t.Contains("type_parameter") || t.Contains("type_specifier"))
            types.Add(t);
        else if (t.Contains("if") || t.Contains("switch") || t.Contains("case") ||
                 t.Contains("conditional") || t.Contains("ternary") || t.Contains("match"))
            branches.Add(t);
        else if (t.Contains("while") || t.Contains("for") || t.Contains("each") ||
                 t.Contains("loop") || t.Contains("until") || t.Contains("repeat"))
            loops.Add(t);

        foreach (var c in node.Children)
            CollectTypes(c, functions, classes, calls, vars, scopes, types, branches, loops);
    }

    private static HashSet<string> Normalize(HashSet<string> raw, params string[] patterns)
    {
        var result = new HashSet<string>();
        foreach (var r in raw)
        {
            foreach (var p in patterns)
            {
                if (r.Contains(p)) { result.Add(r); break; }
            }
        }
        if (result.Count == 0) result.UnionWith(patterns.Select(p => p));
        return result;
    }

    public static int CachedCount => _cache.Count;

    public static void ClearCache() => _cache.Clear();
}
