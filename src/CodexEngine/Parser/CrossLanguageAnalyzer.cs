using System;
using System.Collections.Generic;
using System.Linq;

namespace CodexEngine.Parser;

public enum BoundaryMatchType
{
    STRUCTURAL_BOUNDARY_MATCH,
    SEMANTIC_DATA_FLOW_MATCH
}

public record CrossLanguageLink(
    string SourceFilePath,
    string SourceLanguage,
    string SourceSymbolOrEndpoint,
    string TargetFilePath,
    string TargetLanguage,
    string TargetSymbolOrEndpoint,
    string BoundaryType, // e.g. "HTTP_API_BOUNDARY", "gRPC", "FFI"
    BoundaryMatchType MatchType,
    double Confidence,
    AnalysisMode AnalysisMode
);

public class CrossLanguageAnalyzer
{
    public IReadOnlyList<CrossLanguageLink> TraceBoundary(
        UniversalSemanticModel frontendModel,
        UniversalSemanticModel backendModel)
    {
        var links = new List<CrossLanguageLink>();

        if (frontendModel == null || backendModel == null) return links;

        var frontendCalls = frontendModel.Calls;
        var backendSymbols = backendModel.Symbols;

        foreach (var call in frontendCalls)
        {
            if (call.CalleeName.Contains("fetch") || call.CalleeName.Contains("http") || call.CalleeName.Contains("axios"))
            {
                foreach (var symbol in backendSymbols)
                {
                    if (symbol.Kind == SymbolKind.Method && (symbol.Name.Contains("Post") || symbol.Name.Contains("Get") || symbol.Name.Contains("Create")))
                    {
                        bool dataFlowResolved = backendModel.DataFlow != null && backendModel.DataFlow.Edges.Count > 0;
                        var matchType = dataFlowResolved ? BoundaryMatchType.SEMANTIC_DATA_FLOW_MATCH : BoundaryMatchType.STRUCTURAL_BOUNDARY_MATCH;

                        links.Add(new CrossLanguageLink(
                            frontendModel.FilePath,
                            frontendModel.Language,
                            call.CalleeName,
                            backendModel.FilePath,
                            backendModel.Language,
                            symbol.Name,
                            "HTTP_API_BOUNDARY",
                            matchType,
                            dataFlowResolved ? 0.95 : 0.75,
                            dataFlowResolved ? AnalysisMode.REAL_SEMANTIC_ANALYSIS : AnalysisMode.PARTIAL_SEMANTIC_ANALYSIS
                        ));
                    }
                }
            }
        }

        return links;
    }
}
