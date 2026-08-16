using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace CodexEngine.Parser;

public abstract class SecurityAnalyzer
{
    public abstract string Language { get; }

    public abstract IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent);
}

public class CSharpSecurityAnalyzer : SecurityAnalyzer
{
    private readonly RoslynCodeAnalyzer _roslynAnalyzer;

    public CSharpSecurityAnalyzer(RoslynCodeAnalyzer roslynAnalyzer)
    {
        _roslynAnalyzer = roslynAnalyzer ?? throw new ArgumentNullException(nameof(roslynAnalyzer));
    }

    public override string Language => "csharp";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var result = _roslynAnalyzer.AnalyzeCode(codeContent);
        return result.SecurityFindings.Select(f => f with
        {
            Language = "csharp",
            FilePath = filePath,
            AnalysisReality = AnalysisReality.Real,
            Confidence = 1.0
        }).ToList();
    }
}

public class PythonSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "python";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            int lineNum = i + 1;

            if (Regex.IsMatch(line, @"(?i)(api[_-]?key|secret[_-]?key|secret|password|access[_-]?token|bearer)\s*[:=]\s*['""][^'""]{8,}['""]"))
            {
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    "Potential hardcoded secret or API token detected in Python code.",
                    lineNum,
                    "High",
                    "python",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.80
                ));
            }

            if (Regex.IsMatch(line, @"\b(eval|exec)\s*\("))
            {
                findings.Add(new SecurityFinding(
                    "SEC004_INSECURE_EVAL",
                    "Insecure dynamic execution function (eval/exec) detected.",
                    lineNum,
                    "Critical",
                    "python",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.95
                ));
            }
        }

        return findings;
    }
}

public class TypeScriptSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "typescript";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            int lineNum = i + 1;

            if (Regex.IsMatch(line, @"(?i)(api[_-]?key|secret[_-]?key|secret|password|access[_-]?token|bearer)\s*[:=]\s*['""][^'""]{8,}['""]"))
            {
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    "Potential hardcoded secret or API token detected in TypeScript/JavaScript code.",
                    lineNum,
                    "High",
                    "typescript",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.80
                ));
            }

            if (Regex.IsMatch(line, @"(?i)select\s+.*\s+from\s+.*['""]\s*\+") || Regex.IsMatch(line, @"(?i)select\s+.*\s+from\s+.*""\s*\+"))
            {
                findings.Add(new SecurityFinding(
                    "SEC002_SQL_INJECTION",
                    "SQL query uses dynamic string concatenation or template literal interpolation.",
                    lineNum,
                    "High",
                    "typescript",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.85
                ));
            }
        }

        return findings;
    }
}

public class RustSecurityAnalyzer : SecurityAnalyzer
{
    public override string Language => "rust";

    public override IReadOnlyList<SecurityFinding> Analyze(string filePath, string codeContent)
    {
        var findings = new List<SecurityFinding>();
        var lines = codeContent.Split('\n');

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            int lineNum = i + 1;

            if (Regex.IsMatch(line, @"(?i)(api[_-]?key|secret[_-]?key|secret|password|access[_-]?token|bearer)\s*[:=]\s*['""][^'""]{8,}['""]"))
            {
                findings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET",
                    "Potential hardcoded secret or API token detected in Rust code.",
                    lineNum,
                    "High",
                    "rust",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.80
                ));
            }

            if (line.Contains("unsafe ") || line.Contains("unsafe {"))
            {
                findings.Add(new SecurityFinding(
                    "SEC005_UNSAFE_BLOCK",
                    "Unsafe memory block detected in Rust code.",
                    lineNum,
                    "Medium",
                    "rust",
                    filePath,
                    new SourceSpan(lineNum, 0, lineNum, line.Length),
                    AnalysisReality.Heuristic,
                    0.90
                ));
            }
        }

        return findings;
    }
}
