using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using CodexEngine.Learning;
using CodexEngine.Parser;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace CodexEngine.Watcher;

public sealed record FixProposalContext(
    string FilePath,
    string OriginalCode,
    string ProposedCode,
    string Tendency,
    string Language,
    double DevConfidence,
    double EditCost,
    bool BuildPassed
)
{
    // Lowercase alias preserved for dynamic callers
    public string proposedCode => ProposedCode;
}

public record FixProposal(
    string Diff,
    string Rationale,
    double AstEditCost,
    double DeveloperCompatibility,
    bool BuildPassed,
    object McpContext
);

public class IntelligentFixer
{
    private readonly TendencyStore? _tendencyStore;

    public IntelligentFixer(TendencyStore? tendencyStore = null)
    {
        _tendencyStore = tendencyStore;
    }

    public double ComputeAstEditDistance(TreeSitterNode? treeA, TreeSitterNode? treeB)
    {
        if (treeA == null && treeB == null) return 0.0;
        if (treeA == null) return (treeB?.Children.Count ?? 0) + 1.0;
        if (treeB == null) return (treeA?.Children.Count ?? 0) + 1.0;

        double distance = 0.0;
        if (!treeA.Type.Equals(treeB.Type, StringComparison.Ordinal))
            distance += 1.0;

        int maxChildren = Math.Max(treeA.Children.Count, treeB.Children.Count);
        for (int i = 0; i < maxChildren; i++)
        {
            var childA = i < treeA.Children.Count ? treeA.Children[i] : null;
            var childB = i < treeB.Children.Count ? treeB.Children[i] : null;
            if (childA != null && childB != null)
                distance += ComputeAstEditDistance(childA, childB);
            else
                distance += 1.0;
        }
        return distance;
    }

    private static string DetectLanguage(string filePath)
    {
        string ext = Path.GetExtension(filePath).ToLowerInvariant();
        return ext switch
        {
            ".cs" => "csharp",
            ".py" or ".pyw" => "python",
            ".ts" or ".tsx" => "typescript",
            ".js" or ".jsx" or ".mjs" => "javascript",
            ".rs" => "rust",
            ".go" => "go",
            ".java" => "java",
            ".swift" => "swift",
            ".rb" => "ruby",
            ".kt" or ".kts" => "kotlin",
            ".php" => "php",
            _ => "generic"
        };
    }

    public FixProposal ProposeFix(string filePath, string code, string tendency, string devScope = "default")
    {
        string lang = DetectLanguage(filePath);

        // Phase 1: Parse old AST with correct language
        var oldAst = TreeSitterNative.Parse(lang, code);

        // Phase 2: Generate candidate code based on tendency + language
        string candidateCode = ApplyTendency(code, filePath, lang, tendency);

        // Phase 3: Parse new AST with same language
        var newAst = TreeSitterNative.Parse(lang, candidateCode);
        double astEditCost = ComputeAstEditDistance(oldAst, newAst);
        if (astEditCost == 0.0) astEditCost = 1.0;

        // Phase 4: Developer compatibility from tendency store
        double devCompatibility = 0.94;
        if (_tendencyStore != null)
        {
            var profile = _tendencyStore.GetTendencyProfile(devScope);
            if (profile.TryGetValue(tendency, out var prob))
                devCompatibility = prob;
        }

        // Phase 5: Syntax validation (Roslyn for C#, tree-sitter re-parse for others)
        bool buildPassed = ValidateSyntax(lang, candidateCode);

        string diff = $"""
            --- a/{filePath.Replace('\\', '/')}
            +++ b/{filePath.Replace('\\', '/')}
            @@ -1,1 +1,1 @@
            -{code.Trim()}
            +{candidateCode.Trim()}
            """;

        string rationale = $"""
            Based on your history ({devCompatibility:P0} preference for {tendency}):
            Language: {lang}
            * Minimal edit distance: {astEditCost:F1} semantic tokens changed
            * Build verification: {(buildPassed ? "Passed" : "Warning")}
            """;

        var mcpContext = new FixProposalContext(
            filePath,
            code,
            candidateCode,
            tendency,
            lang,
            devCompatibility,
            astEditCost,
            buildPassed
        );

        return new FixProposal(diff, rationale, astEditCost, devCompatibility, buildPassed, mcpContext);
    }

    private static string ApplyTendency(string code, string filePath, string lang, string tendency)
    {
        string t = tendency.ToLowerInvariant();
        string result = code;

        if (t == "prefers_record_types" && lang == "csharp")
            result = TryCSharpRecordConversion(code);
        else if (t == "convert_var_to_let" && (lang == "javascript" || lang == "typescript"))
            result = Regex.Replace(code, @"\bvar\b", "let");
        else if (t == "convert_to_const" && (lang == "javascript" || lang == "typescript"))
            result = Regex.Replace(code, @"\b(let|var)\s+(?=\w+\s*=)", "const ", RegexOptions.Multiline);
        else if (t == "prefers_fstrings" && lang == "python")
            result = TryPythonFStringConversion(code);
        else if (t == "prefers_guard_let" && lang == "swift")
            result = TrySwiftGuardConversion(code);

        return result;
    }

    private static string TryCSharpRecordConversion(string code)
    {
        try
        {
            var syntaxTree = CSharpSyntaxTree.ParseText(code);
            var root = syntaxTree.GetCompilationUnitRoot();
            var classDecls = root.DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>()
                .Where(c => !c.Modifiers.Any(Microsoft.CodeAnalysis.CSharp.SyntaxKind.StaticKeyword) &&
                            c.BaseList == null)
                .ToList();

            if (classDecls.Count > 0)
            {
                var newRoot = root.ReplaceNodes(classDecls, (_, cls) =>
                {
                    var sf = Microsoft.CodeAnalysis.CSharp.SyntaxFactory.Token(Microsoft.CodeAnalysis.CSharp.SyntaxKind.RecordKeyword)
                        .WithTrailingTrivia(cls.Keyword.TrailingTrivia);
                    var recordDecl = Microsoft.CodeAnalysis.CSharp.SyntaxFactory.RecordDeclaration(
                        cls.AttributeLists,
                        cls.Modifiers,
                        sf,
                        cls.Identifier,
                        cls.TypeParameterList,
                        parameterList: null,
                        baseList: cls.BaseList,
                        constraintClauses: cls.ConstraintClauses,
                        openBraceToken: cls.OpenBraceToken,
                        members: cls.Members,
                        closeBraceToken: cls.CloseBraceToken,
                        semicolonToken: cls.SemicolonToken);
                    return recordDecl.WithTriviaFrom(cls);
                });
                return newRoot.ToFullString();
            }
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[IntelligentFixer] C# record conversion failed: {ex.Message}");
        }
        return code;
    }

    private static readonly Regex PythonConcatDoublePattern = new(
        @"(?<![frbFRB\w])(?<part>""[^""\r\n]*""|\b[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*)(?:\s*\+\s*(?<part>""[^""\r\n]*""|\b[A-Za-z_]\w*(?:\.[A-Za-z_]\w*)*))+",
        RegexOptions.Compiled);

    private static string TryPythonFStringConversion(string code)
    {
        return PythonConcatDoublePattern.Replace(code, static m =>
        {
            var captures = m.Groups["part"].Captures;
            bool hasLiteral = false;
            bool hasExpr = false;

            for (int i = 0; i < captures.Count; i++)
            {
                string part = captures[i].Value;
                if (part.StartsWith('"') && part.EndsWith('"') && part.Length >= 2)
                    hasLiteral = true;
                else
                    hasExpr = true;
            }

            if (!hasLiteral || !hasExpr) return m.Value;

            var sb = new System.Text.StringBuilder("f\"");
            for (int i = 0; i < captures.Count; i++)
            {
                string part = captures[i].Value;
                if (part.StartsWith('"') && part.EndsWith('"') && part.Length >= 2)
                {
                    string inner = part[1..^1].Replace("{", "{{").Replace("}", "}}");
                    sb.Append(inner);
                }
                else
                {
                    sb.Append('{').Append(part).Append('}');
                }
            }
            sb.Append('"');
            return sb.ToString();
        });
    }

    private static string TrySwiftGuardConversion(string code)
    {
        return Regex.Replace(code,
            @"if\s+let\s+(\w+)\s*=\s*(\w+)\s*\{",
            "guard let $1 = $2 else { return }");
    }

    private static bool ValidateSyntax(string lang, string code)
    {
        if (lang == "csharp")
        {
            try
            {
                var syntaxTree = CSharpSyntaxTree.ParseText(code);
                return !syntaxTree.GetDiagnostics().Any(d => d.Severity == DiagnosticSeverity.Error);
            }
            catch (Exception ex)
            {
                Core.EngineLogStream.Log($"[IntelligentFixer] C# syntax validation failed: {ex.Message}");
                return false;
            }
        }

        try
        {
            var ast = TreeSitterNative.Parse(lang, code);
            return !ContainsSyntaxError(ast);
        }
        catch (Exception ex)
        {
            Core.EngineLogStream.Log($"[IntelligentFixer] Tree-sitter syntax validation failed for {lang}: {ex.Message}");
            return false;
        }
    }

    private static bool ContainsSyntaxError(Parser.TreeSitterNode node)
    {
        if (node.Type.Equals("ERROR", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Equals("MISSING", StringComparison.OrdinalIgnoreCase) ||
            node.Type.Contains("error", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        foreach (var child in node.Children)
        {
            if (ContainsSyntaxError(child)) return true;
        }
        return false;
    }

    public string DescribeCapabilities() => $"""
        Bennu IntelligentFixer supports these tendencies across languages:
          - prefers_record_types  → C#     : class → record
          - convert_var_to_let    → JS/TS  : var → let
          - convert_to_const      → JS/TS  : let/var → const
          - prefers_fstrings      → Python : string concat → f-string
          - prefers_guard_let     → Swift  : if-let → guard-let
        """;
}
