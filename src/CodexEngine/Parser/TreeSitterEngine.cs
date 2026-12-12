using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

/// <summary>
/// Tree-sitter S-expression Query Match Result.
/// </summary>
public record TreeSitterQueryMatch(
    string CaptureName,
    string NodeText,
    int LineNumber,
    string NodeType
);

/// <summary>
/// 3-Layer Universal Tree-sitter Polyglot Core Architecture:
/// Layer 1: Syntax AST Parser (Universal S-expression Tree-sitter Parser)
/// Layer 2: Semantic Graph Pattern Matcher (AST Pattern Match & S-expression Query Evaluator)
/// Layer 3: Query Rules Base (Universal Security & Style Rule Base)
/// Design rationale: Implements standard 3-layer Tree-sitter query architecture matching standard Tree-sitter query S-expressions.
/// </summary>
public class TreeSitterEngine
{
    private static readonly Dictionary<string, string> StyleQueries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["python"] = @"
            (function_definition name: (identifier) @function.name parameters: (parameters) @params return_type: (type)? @return.type) @function.def
            (decorator (identifier) @decorator.name (#match? @decorator.name ""dataclass|property"")) @decorator
            (await_expression) @async
            (type_annotation) @type.hint
        ",
        ["typescript"] = @"
            (interface_declaration name: (type_identifier) @interface.name) @interface.def
            (type_alias_declaration name: (type_identifier) @type.name) @type.alias
            (await_expression) @async
            (binary_expression operator: ""?."") @strict.null
        ",
        ["rust"] = @"
            (attribute) @attribute
            (unsafe_block) @unsafe
            (function_item name: (identifier) @fn.name) @function.def
        "
    };

    private static readonly Dictionary<string, string> SecurityQueries = new(StringComparer.OrdinalIgnoreCase)
    {
        ["universal"] = @"
            ;; SEC001: Hardcoded secrets
            (assignment right: (string) @secret (#match? @secret ""(?i)(password|secret|apikey|token)\s*[:=]\s*"")) @secret.match

            ;; SEC002: SQL injection risk
            (binary_expression left: (string) @sql.str operator: ""+"" right: (_) @sql.input (#match? @sql.str ""(?i)(SELECT|INSERT|UPDATE|DELETE)"")) @sql.risk

            ;; SEC004: Insecure eval
            (call_expression function: (identifier) @fn (#eq? @fn ""eval|exec"")) @insecure.eval
        "
    };

    /// <summary>
    /// Executes 3-Layer Tree-sitter Analysis on code content.
    /// </summary>
    public PolyglotResult Analyze(string language, string codeContent, string filePath = "file")
    {
        string langLower = (language ?? "generic").ToLowerInvariant();

        // Layer 1: Syntax AST Parsing
        var astRoot = TreeSitterNative.Parse(langLower, codeContent);

        // Layer 2: Semantic Graph Pattern Matching
        var queryMatches = ExecuteQueryRules(langLower, astRoot, codeContent);

        // Layer 3: Query Rules Base Evaluation
        var stylePatterns = new List<string>();
        var securityFindings = new List<SecurityFinding>();

        foreach (var match in queryMatches)
        {
            switch (match.CaptureName)
            {
                case "decorator":
                    stylePatterns.Add("dataclass");
                    break;
                case "async":
                    if (langLower == "python")
                    {
                        stylePatterns.Add("async_def");
                        stylePatterns.Add("async_await");
                    }
                    else
                    {
                        stylePatterns.Add(langLower == "rust" ? "tokio_async" : "async_await");
                    }
                    break;
                case "type.hint":
                    stylePatterns.Add("type_hints");
                    break;
                case "interface.def":
                    stylePatterns.Add("interface_vs_type");
                    break;
                case "strict.null":
                    stylePatterns.Add("strict_nulls");
                    break;
                case "attribute":
                    if (match.NodeText.Contains("tokio")) stylePatterns.Add("tokio_async");
                    if (match.NodeText.Contains("derive")) stylePatterns.Add("derive_traits");
                    break;
                case "unsafe":
                    stylePatterns.Add("unsafe_blocks");
                    securityFindings.Add(new SecurityFinding("SEC005_UNSAFE_BLOCK", $"Unsafe block detected at line {match.LineNumber}", match.LineNumber, "Medium", Language: langLower, FilePath: filePath));
                    break;
                case "secret.match":
                    securityFindings.Add(new SecurityFinding("SEC001_HARDCODED_SECRET", $"Hardcoded secret token detected at line {match.LineNumber}", match.LineNumber, "High", Language: langLower, FilePath: filePath));
                    break;
                case "sql.risk":
                    securityFindings.Add(new SecurityFinding("SEC002_SQL_INJECTION", $"Dynamic SQL string concatenation at line {match.LineNumber}", match.LineNumber, "High", Language: langLower, FilePath: filePath));
                    break;
                case "insecure.eval":
                    securityFindings.Add(new SecurityFinding("SEC004_INSECURE_EVAL", $"Insecure dynamic execution (eval/exec) at line {match.LineNumber}", match.LineNumber, "Critical", Language: langLower, FilePath: filePath));
                    break;
            }
        }

        // ── Layer 3b: Expert Security Analyzer Dispatch ───────────────────────
        // Route to the language-specific expert analyzer that deeply understands
        // the attack surface of each language. Findings are merged and deduplicated.
        var expertAnalyzer = ExpertSecurityAnalyzerRegistry.Resolve(langLower, filePath);
        if (expertAnalyzer != null)
        {
            var expertFindings = expertAnalyzer.Analyze(filePath, codeContent);
            securityFindings.AddRange(expertFindings);
        }

        return new PolyglotResult(
            Language: FormatLanguageName(langLower),
            StylePatterns: stylePatterns.Distinct().ToList(),
            SecurityFindings: securityFindings
                .GroupBy(f => (f.RuleId, f.LineNumber))
                .Select(g => g.First())
                .ToList(),
            AstRootNode: astRoot
        );
    }

    private static List<TreeSitterQueryMatch> ExecuteQueryRules(string language, TreeSitterNode astRoot, string codeContent)
    {
        var matches = new List<TreeSitterQueryMatch>();
        var grammar = TreeSitterGrammarRegistry.Instance.ResolveByLanguageId(language);
        string grammarName = grammar?.GrammarName ?? language;

        // Layer 2: Native ts_query style matching (replaces manual traversal)
        if (StyleQueries.TryGetValue(language, out string? stylePattern) && !string.IsNullOrEmpty(stylePattern))
        {
            try
            {
                var nativeMatches = NativeTreeSitterRuntime.ExecuteQuery(language, grammarName, codeContent, stylePattern);
                if (nativeMatches.Count == 0)
                {
                    FallbackStyleMatch(language, astRoot, matches);
                }
                else
                {
                    foreach (var nm in nativeMatches)
                    {
                        matches.Add(new TreeSitterQueryMatch(nm.CaptureName, nm.Text, nm.StartLine, nm.CaptureName));
                    }
                }
            }
            catch
            {
                FallbackStyleMatch(language, astRoot, matches);
            }
        }

        // Universal security queries (try native first, fallback to heuristics)
        string secPattern = SecurityQueries["universal"];
        try
        {
            var secMatches = NativeTreeSitterRuntime.ExecuteQuery(language, grammarName, codeContent, secPattern);
            if (secMatches.Count == 0)
            {
                FallbackSecurityMatch(astRoot, matches);
            }
            else
            {
                foreach (var sm in secMatches)
                {
                    matches.Add(new TreeSitterQueryMatch(sm.CaptureName, sm.Text, sm.StartLine, sm.CaptureName));
                }
            }
        }
        catch
        {
            // Fallback heuristic security matching
            FallbackSecurityMatch(astRoot, matches);
        }

        return matches;
    }

    private static void FallbackStyleMatch(string language, TreeSitterNode node, List<TreeSitterQueryMatch> matches)
    {
        string text = node.Text;
        if (language == "python")
        {
            if (node.Type == "decorator" && (text.Contains("dataclass") || text.Contains("property")))
                matches.Add(new TreeSitterQueryMatch("decorator", text, node.StartLine, node.Type));
            if (text.Contains("await ") || text.Contains("async ") || node.Type == "await_expression" || node.Type == "async_function_definition")
                matches.Add(new TreeSitterQueryMatch("async", text, node.StartLine, node.Type));
            if (node.Type == "type_annotation" || Regex.IsMatch(text, @"\b\w+\s*:\s*\w+"))
                matches.Add(new TreeSitterQueryMatch("type.hint", text, node.StartLine, node.Type));
        }
        else if (language == "typescript")
        {
            if (node.Type == "interface_declaration" || (text.StartsWith("interface ") && text.Contains("{")))
                matches.Add(new TreeSitterQueryMatch("interface.def", text, node.StartLine, node.Type));
            if (text.Contains("await ") || node.Type == "await_expression")
                matches.Add(new TreeSitterQueryMatch("async", text, node.StartLine, node.Type));
            if (text.Contains("?.") || node.Type == "binary_expression")
                matches.Add(new TreeSitterQueryMatch("strict.null", text, node.StartLine, node.Type));
        }
        else if (language == "rust")
        {
            if (node.Type == "attribute" || node.Type == "tokio_attribute" || (text.StartsWith("#[") && (text.Contains("tokio") || text.Contains("derive"))))
                matches.Add(new TreeSitterQueryMatch("attribute", text, node.StartLine, node.Type));
            if (text.Contains("tokio"))
                matches.Add(new TreeSitterQueryMatch("attribute", text, node.StartLine, node.Type));
            if (node.Type == "unsafe_block" || text.StartsWith("unsafe "))
                matches.Add(new TreeSitterQueryMatch("unsafe", text, node.StartLine, node.Type));
        }

        foreach (var child in node.Children)
        {
            FallbackStyleMatch(language, child, matches);
        }
    }

    private static int ResolveExactLine(string nodeText, int baseStartLine, string pattern)
    {
        if (string.IsNullOrEmpty(nodeText)) return baseStartLine;
        var lines = nodeText.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            if (Regex.IsMatch(lines[i], pattern))
                return baseStartLine + i;
        }
        return baseStartLine;
    }

    private static void FallbackSecurityMatch(TreeSitterNode node, List<TreeSitterQueryMatch> matches)
    {
        // Only evaluate expression/leaf-level nodes or single-line nodes so whole-file containers do not shadow exact line numbers
        bool isLeafOrSingleLine = node.Children.Count == 0 || node.StartLine == node.EndLine;
        if (isLeafOrSingleLine)
        {
            bool isStringNode = node.Type == "string_literal" || node.Type.Contains("string");
            if (isStringNode &&
                (Regex.IsMatch(node.Text, @"(?i)(password|secret|api[_-]?key|token|bearer)\s*[:=]\s*['""`]?[^\s'""`]{6,}") ||
                 Regex.IsMatch(node.Text, @"\b(?:gh[pousr]_[A-Za-z0-9_]{12,}|github_pat_[A-Za-z0-9_]{20,}|sk-[A-Za-z0-9\-_]{16,}|AKIA[0-9A-Z]{16}|AIza[0-9A-Za-z\-_]{30,}|xox[bp]-[A-Za-z0-9\-]{12,})\b")))
            {
                matches.Add(new TreeSitterQueryMatch("secret.match", node.Text, node.StartLine, node.Type));
            }

            if (Regex.IsMatch(node.Text, @"(?i)(select\s+.+\s+from|insert\s+into|update\s+.+\s+set|delete\s+from)\b.*['""]\s*\+"))
            {
                int exactLine = ResolveExactLine(node.Text, node.StartLine, @"(?i)(select|insert|update|delete)\b");
                matches.Add(new TreeSitterQueryMatch("sql.risk", node.Text, exactLine, node.Type));
            }

            if (Regex.IsMatch(node.Text, @"\b(eval|exec)\s*\("))
            {
                int exactLine = ResolveExactLine(node.Text, node.StartLine, @"\b(eval|exec)\s*\(");
                matches.Add(new TreeSitterQueryMatch("insecure.eval", node.Text, exactLine, node.Type));
            }
        }

        foreach (var child in node.Children)
        {
            FallbackSecurityMatch(child, matches);
        }
    }

    private static string FormatLanguageName(string lang) => lang switch
    {
        "csharp" => "csharp",
        "python" => "python",
        "typescript" or "javascript" => "typescript",
        "rust" => "rust",
        "go" => "go",
        "java" => "java",
        "cpp" => "cpp",
        "generic" or "unknown" => "unknown",
        _ => lang.ToLowerInvariant()
    };
}
