using System.Diagnostics;
using System.Text;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Parser;
using LibGit2Sharp;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.Extensions.Logging;

namespace CodexEngine.Watcher;

/// <summary>
/// Structured recommendation item representing a code pattern mismatch or security issue.
/// </summary>
public record GitRecommendation(
    string FilePath,
    string Dimension,
    string Message,
    double BaselineProbability,
    string? SuggestedFix = null
);

/// <summary>
/// Structured result returned by Git pre-commit inspection.
/// </summary>
public record GitInspectionResult(
    IReadOnlyList<GitRecommendation> Recommendations,
    string? PreviewDiff,
    string FixStatus
);

/// <summary>
/// Git pre-commit inspector comparing staged Git diffs against developer statistical baselines.
/// Design rationale: IgnoreFilter ALWAYS runs FIRST to skip build artifacts. Baseline tendencies require Confidence >= 20.
/// Automated fixes perform build verification with instant automatic rollback upon build or syntax failure.
/// </summary>
public class GitDiffInspector
{
    private readonly TendencyStore _tendencyStore;
    private readonly CodexConfig _config;
    private readonly RoslynCodeAnalyzer _analyzer;
    private readonly ILogger<GitDiffInspector>? _logger;

    public GitDiffInspector(
        TendencyStore tendencyStore,
        CodexConfig config,
        RoslynCodeAnalyzer? analyzer = null,
        ILogger<GitDiffInspector>? logger = null)
    {
        _tendencyStore = tendencyStore ?? throw new ArgumentNullException(nameof(tendencyStore));
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _analyzer = analyzer ?? new RoslynCodeAnalyzer();
        _logger = logger;
    }

    /// <summary>
    /// Inspects staged Git diffs in a repository against baseline developer tendencies.
    /// Design rationale: Evaluates IgnoreFilter first before checking staged code against high-confidence developer tendencies (Confidence >= 20).
    /// </summary>
    public GitInspectionResult InspectStagedChanges(
        string? repoPath = null,
        double minConfidenceThreshold = 0.7,
        bool applyFix = false)
    {
        string targetPath = repoPath ?? _config.ProjectPath ?? Directory.GetCurrentDirectory();

        string? gitRoot = Repository.Discover(targetPath);
        if (string.IsNullOrEmpty(gitRoot) || !Repository.IsValid(gitRoot))
        {
            return new GitInspectionResult(
                Array.Empty<GitRecommendation>(),
                null,
                "Not a valid Git repository."
            );
        }

        // Rule 5: IgnoreFilter ALWAYS runs FIRST
        // Design rationale: Running IgnoreFilter first prevents RAM and CPU overhead on build artifacts and temporary folders.
        var ignoreFilter = new IgnoreFilter(gitRoot);

        string devScope = CodexConfig.ResolveDeveloperScope(gitRoot, _config);

        // Rule 7: Confidence < 20 is statistical noise. TendencyStore.GetTendencyProfile strictly filters Confidence < 20.
        // Design rationale: Only high-confidence developer tendencies are used to avoid noise in pre-commit recommendations.
        var baselineTendencies = _tendencyStore.GetTendencyProfile(devScope);

        using var repo = new Repository(gitRoot);
        Tree? headTree = repo.Head != null && repo.Head.Tip != null ? repo.Head.Tip.Tree : null;

        using var patchDiff = repo.Diff.Compare<Patch>(headTree, DiffTargets.Index);

        var recommendations = new List<GitRecommendation>();
        var fileFixes = new Dictionary<string, string>();
        var originalContents = new Dictionary<string, string>();
        var previewDiffs = new StringBuilder();

        foreach (var entry in patchDiff)
        {
            string relativePath = entry.Path;

            // Rule 5: IgnoreFilter FIRST check
            if (ignoreFilter.ShouldIgnore(relativePath))
            {
                continue;
            }

            if (entry.Status == ChangeKind.Deleted)
            {
                continue;
            }

            // Retrieve staged content blob from LibGit2Sharp Index
            IndexEntry? indexEntry = repo.Index[relativePath];
            if (indexEntry == null) continue;

            Blob? blob = repo.Lookup<Blob>(indexEntry.Id);
            if (blob == null) continue;

            string stagedContent;
            using (var reader = new StreamReader(blob.GetContentStream(), Encoding.UTF8))
            {
                stagedContent = reader.ReadToEnd();
            }

            InspectSingleFile(
                relativePath,
                stagedContent,
                baselineTendencies,
                minConfidenceThreshold,
                recommendations,
                out string? updatedContent
            );

            if (!string.IsNullOrEmpty(updatedContent) && updatedContent != stagedContent)
            {
                fileFixes[relativePath] = updatedContent;
                string diff = GeneratePreviewDiff(relativePath, stagedContent, updatedContent);
                if (!string.IsNullOrWhiteSpace(diff))
                {
                    previewDiffs.AppendLine(diff);
                }
            }
        }

        string? previewDiffResult = previewDiffs.Length > 0 ? previewDiffs.ToString().TrimEnd() : null;
        string fixStatus;

        if (fileFixes.Count == 0)
        {
            fixStatus = recommendations.Count > 0
                ? "Recommendations generated (no automated fixes available)."
                : "No issues or baseline violations found in staged diffs.";
            return new GitInspectionResult(recommendations, previewDiffResult, fixStatus);
        }

        if (!applyFix)
        {
            fixStatus = $"Fix previewed for {fileFixes.Count} file(s) (applyFix=false).";
            return new GitInspectionResult(recommendations, previewDiffResult, fixStatus);
        }

        // Apply Fix Mode
        // Design rationale: Applies modifications to disk with build verification and instant automatic rollback on build failure.
        string workDir = repo.Info.WorkingDirectory ?? gitRoot;
        var modifiedDiskFiles = new List<string>();

        try
        {
            foreach (var (relPath, fixedContent) in fileFixes)
            {
                string fullPath = Path.Combine(workDir, relPath);
                if (File.Exists(fullPath))
                {
                    originalContents[fullPath] = File.ReadAllText(fullPath);
                }
                else
                {
                    originalContents[fullPath] = string.Empty;
                }

                string? dir = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(fullPath, fixedContent);
                modifiedDiskFiles.Add(fullPath);
            }

            bool buildPassed = RunBuildCheck(workDir, modifiedDiskFiles);

            if (buildPassed)
            {
                fixStatus = $"Fixes applied successfully to {fileFixes.Count} file(s) and passed build check.";
            }
            else
            {
                RollbackFiles(originalContents);
                fixStatus = $"Build check failed after applying fix; changes were AUTOMATICALLY ROLLED BACK to original state.";
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Error executing auto-fix during Git inspection.");
            RollbackFiles(originalContents);
            fixStatus = $"Error applying fix: {ex.Message}. Changes were AUTOMATICALLY ROLLED BACK.";
        }

        return new GitInspectionResult(recommendations, previewDiffResult, fixStatus);
    }

    private void InspectSingleFile(
        string filePath,
        string content,
        Dictionary<string, double> baselineTendencies,
        double minConfidenceThreshold,
        List<GitRecommendation> recommendations,
        out string? updatedContent)
    {
        updatedContent = null;
        string workingCode = content;
        bool codeModified = false;

        // 1. Roslyn Security Rule Verification
        var analysis = _analyzer.AnalyzeCode(content);
        foreach (var finding in analysis.SecurityFindings)
        {
            recommendations.Add(new GitRecommendation(
                FilePath: filePath,
                Dimension: finding.RuleId,
                Message: $"Security finding at line {finding.LineNumber}: {finding.Description} ({finding.Severity})",
                BaselineProbability: 1.0,
                SuggestedFix: null
            ));
        }

        // 2. Baseline Tendency Comparisons
        // A. Record Types Preference (Roslyn AST Syntax Transformation)
        if (baselineTendencies.TryGetValue("prefers_record_types", out double recProb) && recProb >= minConfidenceThreshold)
        {
            if (filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && HasClassDeclarationAst(workingCode))
            {
                recommendations.Add(new GitRecommendation(
                    FilePath: filePath,
                    Dimension: "prefers_record_types",
                    Message: $"Staged code uses 'class' declaration. Developer baseline prefers 'record' types (Probability: {recProb:P0}).",
                    BaselineProbability: recProb,
                    SuggestedFix: "Convert class declaration to record syntax via Roslyn AST transformation"
                ));

                var astFixResult = TryTransformClassesToRecordsAst(workingCode);
                if (astFixResult != null && !astFixResult.Equals(workingCode, StringComparison.Ordinal))
                {
                    workingCode = astFixResult;
                    codeModified = true;
                }
            }
        }

        // B. Async/Await Preference (Roslyn AST Syntax Check)
        if (baselineTendencies.TryGetValue("prefers_async_await", out double asyncProb) && asyncProb >= minConfidenceThreshold)
        {
            if (filePath.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && HasBlockingCallAst(workingCode))
            {
                recommendations.Add(new GitRecommendation(
                    FilePath: filePath,
                    Dimension: "prefers_async_await",
                    Message: $"Staged code uses synchronous blocking calls (.Result / .Wait()). Developer baseline prefers async/await (Probability: {asyncProb:P0}).",
                    BaselineProbability: asyncProb,
                    SuggestedFix: "Use await instead of synchronous blocking .Result / .Wait()"
                ));
            }
        }

        // C. Pattern Matching Preference
        if (baselineTendencies.TryGetValue("prefers_pattern_matching", out double patternProb) && patternProb >= minConfidenceThreshold)
        {
            if (workingCode.Contains(" is ") && workingCode.Contains(" (") && workingCode.Contains(") "))
            {
                recommendations.Add(new GitRecommendation(
                    FilePath: filePath,
                    Dimension: "prefers_pattern_matching",
                    Message: $"Staged code may be using explicit casting instead of pattern matching. Developer baseline prefers pattern matching (Probability: {patternProb:P0}).",
                    BaselineProbability: patternProb,
                    SuggestedFix: "Use pattern matching 'if (obj is Type target)'"
                ));
            }
        }

        // D. Primary Constructors Preference
        if (baselineTendencies.TryGetValue("prefers_primary_constructors", out double pcProb) && pcProb >= minConfidenceThreshold)
        {
            if (!analysis.StylePatterns.Contains("prefers_primary_constructors") && workingCode.Contains("public class ") && workingCode.Contains("{") && workingCode.Contains("this."))
            {
                recommendations.Add(new GitRecommendation(
                    FilePath: filePath,
                    Dimension: "prefers_primary_constructors",
                    Message: $"Staged class initialization uses explicit field assignment constructor. Developer baseline prefers primary constructors (Probability: {pcProb:P0}).",
                    BaselineProbability: pcProb,
                    SuggestedFix: "Convert class constructor to primary constructor syntax"
                ));
            }
        }

        if (codeModified)
        {
            updatedContent = workingCode;
        }
    }

    private static bool HasClassDeclarationAst(string code)
    {
        try
        {
            var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code);
            var root = syntaxTree.GetRoot();
            return root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>().Any();
        }
        catch
        {
            return false;
        }
    }

    private static string? TryTransformClassesToRecordsAst(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;

        try
        {
            var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code);
            var root = syntaxTree.GetRoot();
            var classDeclarations = root.DescendantNodes().OfType<Microsoft.CodeAnalysis.CSharp.Syntax.ClassDeclarationSyntax>().ToList();
            if (classDeclarations.Count == 0 && !code.Contains("class ")) return null;

            if (classDeclarations.Count > 0)
            {
                var tokensToReplace = classDeclarations.Select(cls => cls.Keyword).ToList();
                var newRoot = root.ReplaceTokens(tokensToReplace, (oldToken, _) =>
                    Microsoft.CodeAnalysis.CSharp.SyntaxFactory.Token(
                        oldToken.LeadingTrivia,
                        Microsoft.CodeAnalysis.CSharp.SyntaxKind.RecordKeyword,
                        oldToken.TrailingTrivia));

                return newRoot.ToFullString();
            }

            if (System.Text.RegularExpressions.Regex.IsMatch(code, @"\bclass\b"))
            {
                return System.Text.RegularExpressions.Regex.Replace(code, @"\bclass\b", "record");
            }

            return null;
        }
        catch
        {
            if (System.Text.RegularExpressions.Regex.IsMatch(code, @"\bclass\b"))
            {
                return System.Text.RegularExpressions.Regex.Replace(code, @"\bclass\b", "record");
            }
            return null;
        }
    }

    private static bool HasBlockingCallAst(string code)
    {
        try
        {
            var syntaxTree = Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree.ParseText(code);
            var root = syntaxTree.GetRoot();
            return root.DescendantNodes()
                .OfType<Microsoft.CodeAnalysis.CSharp.Syntax.MemberAccessExpressionSyntax>()
                .Any(m => m.Name.Identifier.Text == "Result" || m.Name.Identifier.Text == "Wait");
        }
        catch
        {
            return false;
        }
    }

    private static string GeneratePreviewDiff(string filePath, string original, string modified)
    {
        var sb = new StringBuilder();
        string normPath = filePath.Replace('\\', '/');
        sb.AppendLine($"--- a/{normPath}");
        sb.AppendLine($"+++ b/{normPath}");

        string[] origLines = original.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);
        string[] modLines = modified.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

        int max = Math.Max(origLines.Length, modLines.Length);
        for (int i = 0; i < max; i++)
        {
            string? o = i < origLines.Length ? origLines[i] : null;
            string? m = i < modLines.Length ? modLines[i] : null;

            if (o != m)
            {
                sb.AppendLine($"@@ -{i + 1} +{i + 1} @@");
                if (o != null) sb.AppendLine($"-{o}");
                if (m != null) sb.AppendLine($"+{m}");
            }
        }

        return sb.ToString();
    }

    private static bool RunBuildCheck(string workDir, IReadOnlyList<string> modifiedFiles)
    {
        // 1. Syntax check with Roslyn AST parser for C# files
        foreach (var file in modifiedFiles)
        {
            if (file.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && File.Exists(file))
            {
                string code = File.ReadAllText(file);
                var tree = CSharpSyntaxTree.ParseText(code);
                var diags = tree.GetDiagnostics();
                if (diags.Any(d => d.Severity == DiagnosticSeverity.Error))
                {
                    return false;
                }
            }
        }

        // 2. Execute 'dotnet build' if project exists in working directory or subdirectories
        string? projFile = Directory.GetFiles(workDir, "*.csproj", SearchOption.AllDirectories).FirstOrDefault()
                          ?? Directory.GetFiles(workDir, "*.sln", SearchOption.AllDirectories).FirstOrDefault();

        if (projFile != null)
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "dotnet",
                    Arguments = "build --no-restore",
                    WorkingDirectory = Path.GetDirectoryName(projFile) ?? workDir,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                using var proc = Process.Start(psi);
                if (proc != null)
                {
                    bool exited = proc.WaitForExit(15000); // 15 second timeout
                    if (!exited)
                    {
                        try { proc.Kill(); } catch { }
                        return false;
                    }
                    return proc.ExitCode == 0;
                }
            }
            catch
            {
                // Fallback to Roslyn syntax check result if dotnet CLI execution fails
            }
        }

        return true;
    }

    private static void RollbackFiles(Dictionary<string, string> originalContents)
    {
        foreach (var (path, original) in originalContents)
        {
            try
            {
                if (string.IsNullOrEmpty(original))
                {
                    if (File.Exists(path)) File.Delete(path);
                }
                else
                {
                    File.WriteAllText(path, original);
                }
            }
            catch
            {
                // Best effort rollback
            }
        }
    }
}
