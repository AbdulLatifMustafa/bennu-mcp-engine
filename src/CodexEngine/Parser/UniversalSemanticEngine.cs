using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using CodexEngine.Learning;

namespace CodexEngine.Parser;

public record SemanticDeclaration(
    string Name,
    string Kind,
    int Line,
    int Column,
    int EndLine,
    int EndColumn,
    string Scope,
    string? TypeAnnotation
);

public record SemanticReference(
    string Name,
    int Line,
    int Column,
    string? ResolvedDeclarationName
);

public record SemanticCallEdge(
    string CallerName,
    string CalleeName,
    int Line
);

public record SemanticScope(
    string Name,
    string Kind,
    int Depth,
    int SymbolCount
);

public record SemanticEnrichment(
    IReadOnlyList<SemanticDeclaration> Declarations,
    IReadOnlyList<SemanticReference> References,
    IReadOnlyList<SemanticCallEdge> CallEdges,
    IReadOnlyList<SemanticScope> Scopes,
    int TotalNamedSymbols,
    int MaxScopeDepth,
    double ConfidenceScore
);

public static class UniversalSemanticEngine
{
    public static SemanticEnrichment Analyze(TreeSitterNode root, string? filePath = null, string? language = null)
    {
        var decls = new List<SemanticDeclaration>();
        var refs = new List<SemanticReference>();
        var calls = new List<SemanticCallEdge>();
        var scopes = new List<SemanticScope>();
        var scopeStack = new List<string> { "global" };

        Walk(root, 0, scopeStack, decls, refs, calls, scopes);

        // Ingest declarations into ProjectSymbolIndex for cross-file resolution
        if (!string.IsNullOrEmpty(filePath) && !string.IsNullOrEmpty(language))
        {
            var enrichment = new SemanticEnrichment(decls.AsReadOnly(), refs.AsReadOnly(), calls.AsReadOnly(),
                scopes.AsReadOnly(), decls.Select(d => d.Name).Distinct().Count(),
                scopes.Count > 0 ? scopes.Max(s => s.Depth) : 0, 0.0);
            ProjectSymbolIndex.Ingest(enrichment, filePath, language);
        }

        var uniqueSymbols = decls.Select(d => d.Name).Distinct().Count();
        var maxDepth = scopes.Count > 0 ? scopes.Max(s => s.Depth) : 0;
        double confidence = !string.IsNullOrEmpty(language)
            ? ConfidenceCalibrator.Calibrate(
                new SemanticEnrichment(decls.AsReadOnly(), refs.AsReadOnly(), calls.AsReadOnly(),
                    scopes.AsReadOnly(), uniqueSymbols, maxDepth, 0.0),
                language, root.Children.Count + 1)
            : ComputeConfidence(decls, refs, calls);

        return new SemanticEnrichment(
            decls.AsReadOnly(),
            refs.AsReadOnly(),
            calls.AsReadOnly(),
            scopes.AsReadOnly(),
            uniqueSymbols,
            maxDepth,
            confidence
        );
    }

    private static double ComputeConfidence(
        List<SemanticDeclaration> decls,
        List<SemanticReference> refs,
        List<SemanticCallEdge> calls)
    {
        if (decls.Count == 0) return 0.0;
        double resolvedRatio = refs.Count > 0
            ? (double)refs.Count(r => r.ResolvedDeclarationName != null) / refs.Count
            : 0.0;
        double callRatio = decls.Count > 0
            ? (double)calls.Count / Math.Max(decls.Count, 1)
            : 0.0;
        double declDensity = Math.Min(decls.Count / 20.0, 1.0);
        return Math.Clamp(0.4 + 0.3 * resolvedRatio + 0.15 * callRatio + 0.15 * declDensity, 0.0, 1.0);
    }

    private static void Walk(
        TreeSitterNode node, int depth,
        List<string> scopeStack,
        List<SemanticDeclaration> decls,
        List<SemanticReference> refs,
        List<SemanticCallEdge> calls,
        List<SemanticScope> scopes)
    {
        string type = node.Type;
        string text = node.Text?.Trim() ?? "";
        int comma = text.IndexOfAny(new[] { ' ', '(', '{', '\n', '\r' });
        string firstName = comma > 0 ? text[..comma] : text;

        bool pushedScope = false;

        if (IsDeclarationType(type))
        {
            string name = ExtractDeclarationName(node, type, firstName);
            string kind = MapDeclKind(type);
            int line = node.StartLine;

            if (!string.IsNullOrEmpty(name) && name.Length < 80 && !name.Contains('"'))
            {
                var scope = string.Join(".", scopeStack);
                string? typeAnnot = ExtractTypeAnnotation(node);
                decls.Add(new SemanticDeclaration(name, kind, line, node.StartColumn, node.EndLine, node.EndColumn, scope, typeAnnot));

                if (IsScopeIntroducer(type))
                {
                    scopeStack.Add(name);
                    scopes.Add(new SemanticScope(name, kind, scopeStack.Count - 1, 0));
                    pushedScope = true;
                }
            }
        }

        if (IsCallType(type))
        {
            string callee = ExtractCallName(node, firstName);
            string caller = scopeStack.Count > 1 ? scopeStack[^1] : "global";
            if (!string.IsNullOrEmpty(callee) && callee.Length < 80)
            {
                calls.Add(new SemanticCallEdge(caller, callee, node.StartLine));
            }
        }

        if (IsReferenceType(type) || (type == "identifier" && depth > 0))
        {
            string? resolved = null;
            var parent = node.Text?.Trim();
            if (!string.IsNullOrEmpty(parent) && parent.Length < 80)
            {
                resolved = decls
                    .Where(d => d.Name.Equals(parent, StringComparison.OrdinalIgnoreCase))
                    .Select(d => d.Name)
                    .FirstOrDefault();

                if (resolved == null)
                {
                    var global = ProjectSymbolIndex.Resolve(parent, "", "");
                    if (global != null)
                        resolved = global.Name;
                }
            }
            refs.Add(new SemanticReference(text, node.StartLine, node.StartColumn, resolved));

            // Text-based call detection: if reference is followed by '(' in source
            string fullText = node.Text ?? "";
            if (!string.IsNullOrEmpty(firstName) && firstName.Length < 80 && fullText.Contains("("))
            {
                bool alreadyAdded = false;
                foreach (var c in calls)
                    if (c.CalleeName == firstName && c.Line == node.StartLine) { alreadyAdded = true; break; }
                if (!alreadyAdded)
                {
                    string caller = scopeStack.Count > 1 ? scopeStack[^1] : "global";
                    calls.Add(new SemanticCallEdge(caller, firstName, node.StartLine));
                }
            }
        }

        foreach (var child in node.Children)
        {
            Walk(child, depth + 1, scopeStack, decls, refs, calls, scopes);
        }

        if (pushedScope && scopeStack.Count > 1)
        {
            scopeStack.RemoveAt(scopeStack.Count - 1);
        }
    }

    private static readonly HashSet<string> RootContainerTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "module", "program", "source_file", "translation_unit", "compilation_unit", "fragment", "block", "statement_block"
    };

    private static readonly HashSet<string> LanguageKeywords = new(StringComparer.OrdinalIgnoreCase)
    {
        "def", "class", "async", "await", "fn", "func", "function", "using", "import", "from",
        "package", "namespace", "public", "private", "protected", "internal", "static", "export",
        "return", "if", "elif", "else", "for", "while", "var", "let", "const", "type", "struct",
        "enum", "trait", "impl", "interface", "record", "pass"
    };

    private static bool IsDeclarationType(string type)
    {
        if (RootContainerTypes.Contains(type)) return false;

        return type.Contains("declaration") || type.Contains("definition") || type.Contains("statement") ||
               type.EndsWith("_specifier") || type.EndsWith("_clause") ||
               type.Contains("function") || type.Contains("method") || type.Contains("constructor") ||
               type.Contains("variable") || type.Contains("parameter") ||
               type.Contains("class") || type.Contains("struct") || type.Contains("interface") ||
               type.Contains("trait") || type.Contains("enum") || type.Contains("union") ||
               type.Contains("record") || type.Contains("protocol") || type.Contains("extension") ||
               type == "mod_item" || type.Contains("namespace") || type.Contains("package") ||
               type.Contains("impl") || type.Contains("type_alias") || type.Contains("typedef") ||
               type.Contains("macro") || type.Contains("fn_") || type.Contains("func_") ||
               type.Contains("def_") || type.Contains("sub_") || type.Contains("let_") ||
               type.Contains("const_") || type.Contains("val_") || type.Contains("var_") ||
               type.Contains("data_") || type.Contains("newtype_") ||
               type == "preproc_function_def" || type == "preproc_def";
    }

    private static bool IsCallType(string type)
    {
        return type.Contains("call") || type.Contains("invocation") || type.Contains("apply") ||
               type.Contains("send") || type.Contains("dispatch") || type == "method_invocation" ||
               type == "function_call" || type == "call_expression";
    }

    private static bool IsReferenceType(string type)
    {
        return type == "identifier" || type == "variable_name" || type == "property_identifier" ||
               type.Contains("reference") || type.Contains("name") ||
               type.EndsWith("_expression") || type.Contains("access");
    }

    private static bool IsScopeIntroducer(string type)
    {
        if (RootContainerTypes.Contains(type)) return false;
        return type.Contains("function") || type.Contains("method") || type.Contains("class") ||
               type.Contains("struct") || type.Contains("interface") || type.Contains("trait") ||
               type.Contains("enum") || type.Contains("module") || type.Contains("namespace") ||
               type.Contains("impl") || type.Contains("block") || type.Contains("body") ||
               type.Contains("record") || type.Contains("protocol") || type.Contains("extension") ||
               type.Contains("program") || type.Contains("file") || type == "declaration_list" ||
               type == "statement_block" || type == "formal_parameters";
    }

    private static string? ExtractTypeAnnotation(TreeSitterNode node)
    {
        // Search children recursively (type nodes may be nested)
        foreach (var c in node.Children)
        {
            string ct = c.Type;
            string ctText = c.Text?.Trim() ?? "";

            // Direct type node
            if ((ct.Contains("type") || ct == "type_identifier" || ct == "predefined_type" ||
                 ct == "type_parameter" || ct.Contains("type_specifier") || ct.Contains("return_type") ||
                 ct.Contains("type_name")) &&
                !string.IsNullOrEmpty(ctText) && ctText.Length < 80 && !ctText.Contains('"') &&
                ctText.Any(char.IsLetter))
                return ctText;

            // Nested: search inside child nodes for type info (e.g. Swift: (name: String) → "String")
            var nested = ExtractTypeAnnotation(c);
            if (nested != null) return nested;
        }
        return null;
    }

    private static string ExtractDeclarationName(TreeSitterNode node, string type, string firstName)
    {
        // Skip false positives: parenthesized types, punctuation-only tokens, and language keywords
        if (firstName.StartsWith('(') || firstName.StartsWith('[') || firstName.StartsWith('{') ||
            firstName == "->" || firstName == "=>" || firstName == ":" ||
            LanguageKeywords.Contains(firstName) ||
            firstName.All(c => !char.IsLetter(c)))
            firstName = "";

        foreach (var c in node.Children)
        {
            string ct = c.Type;
            string ctText = c.Text?.Trim() ?? "";
            if ((ct == "identifier" || ct == "property_identifier" || ct == "name" ||
                 ct == "type_identifier") &&
                !string.IsNullOrEmpty(ctText) && ctText.Length < 80 && !ctText.Contains('"') &&
                !ctText.StartsWith('(') && !LanguageKeywords.Contains(ctText) && ctText.Any(char.IsLetter))
                return ctText;
        }
        if (firstName.Length < 80 && !firstName.Contains('"') && !firstName.Contains("//") &&
            firstName.Any(char.IsLetter))
            return firstName;
        return "";
    }

    private static string ExtractCallName(TreeSitterNode node, string firstName)
    {
        // Try known call node structures first
        foreach (var c in node.Children)
        {
            string ct = c.Type;
            string ctText = c.Text?.Trim() ?? "";
            if ((ct == "identifier" || ct == "property_identifier" || ct == "name" ||
                 ct == "method_name" || ct == "function_name" || ct == "selector" ||
                 ct.Contains("name")) &&
                !string.IsNullOrEmpty(ctText) && ctText.Length < 80 && !ctText.Contains('"') &&
                ctText.Any(char.IsLetter))
                return ctText;

            // Swift: "call" node with child "argument" → search inside
            if (ct.Contains("argument") || ct.Contains("receiver") || ct == "directive")
            {
                var inner = ExtractCallName(c, c.Text?.Trim() ?? "");
                if (!string.IsNullOrEmpty(inner)) return inner;
            }
        }
        // Fallback: first word of node text
        if (firstName.Length < 80 && firstName.Any(char.IsLetter))
            return firstName;
        return "";
    }

    private static string MapDeclKind(string type)
    {
        if (type.Contains("function") || type.Contains("method") || type.Contains("constructor") ||
            type.Contains("fn_") || type.Contains("func_") || type.Contains("def_") || type.Contains("sub_") ||
            type.Contains("proc_")) return "function";
        if (type.Contains("class") || type.Contains("struct") || type.Contains("interface") ||
            type.Contains("trait") || type.Contains("record") || type.Contains("protocol")) return "type";
        if (type.Contains("enum")) return "enum";
        if (type.Contains("module") || type.Contains("namespace") || type.Contains("package")) return "module";
        if (type.Contains("variable") || type.Contains("let_") || type.Contains("const_") ||
            type.Contains("val_") || type.Contains("var_") || type.Contains("parameter")) return "variable";
        if (type.Contains("impl")) return "implementation";
        if (type.Contains("macro") || type.Contains("preproc")) return "macro";
        if (type.Contains("typedef") || type.Contains("alias")) return "alias";
        if (type.Contains("union")) return "union";
        return "other";
    }
}
