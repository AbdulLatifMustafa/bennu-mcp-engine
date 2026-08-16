using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace CodexEngine.Parser;

/// <summary>
/// Universal contract separating language parsing, semantic mapping, and security rules from the pipeline.
/// </summary>
public interface ILanguageAdapter
{
    string LanguageId { get; }

    bool CanHandle(string filePath);

    PolyglotResult Analyze(string filePath, string codeContent);

    IReadOnlyList<UniversalSymbol> ExtractSymbols(string filePath, string codeContent);

    IReadOnlyList<UniversalFlowNode> BuildFlowGraph(string filePath, string codeContent);

    AnalysisCoverage GetCoverageLevel(string analysisArea);

    UniversalSemanticModel GetSemanticModel(string filePath, string codeContent);
}
