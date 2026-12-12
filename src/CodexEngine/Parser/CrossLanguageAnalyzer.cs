using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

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
    string BoundaryType, // e.g. "HTTP_API_BOUNDARY", "CONTRACT_FIELD_MATCH", "CONTRACT_DRIFT_MISSING_ON_BACKEND"
    BoundaryMatchType MatchType,
    double Confidence,
    AnalysisMode AnalysisMode
);

public class CrossLanguageAnalyzer
{
    /// <summary>
    /// Polymorphic contract tracer accepting either full UniversalSemanticModel JSON or lightweight schema DTO JSON
    /// ({ "name": "...", "fields": [...] / "properties": [...] }).
    /// </summary>
    public IReadOnlyList<CrossLanguageLink> TraceContractJson(string frontendJson, string backendJson)
    {
        if (string.IsNullOrWhiteSpace(frontendJson) || string.IsNullOrWhiteSpace(backendJson))
            return Array.Empty<CrossLanguageLink>();

        var jsonOpts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        try
        {
            var frontendModel = JsonSerializer.Deserialize<UniversalSemanticModel>(frontendJson, jsonOpts);
            var backendModel = JsonSerializer.Deserialize<UniversalSemanticModel>(backendJson, jsonOpts);
            if (frontendModel != null && backendModel != null &&
                (frontendModel.Calls?.Count > 0 || backendModel.Symbols?.Count > 0))
            {
                return TraceBoundary(frontendModel, backendModel);
            }
        }
        catch { /* fall back to lightweight DTO schema parsing */ }

        return TraceLightweightContracts(frontendJson, backendJson);
    }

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
            if (call.CalleeName.Contains("fetch", StringComparison.OrdinalIgnoreCase) ||
                call.CalleeName.Contains("http", StringComparison.OrdinalIgnoreCase) ||
                call.CalleeName.Contains("axios", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var symbol in backendSymbols)
                {
                    if (symbol.Kind == SymbolKind.Method &&
                        (symbol.Name.Contains("Post") || symbol.Name.Contains("Get") || symbol.Name.Contains("Create")))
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

    private static IReadOnlyList<CrossLanguageLink> TraceLightweightContracts(string frontendJson, string backendJson)
    {
        var links = new List<CrossLanguageLink>();
        var (feName, feLang, feFields) = ParseLightContract(frontendJson, "frontend");
        var (beName, beLang, beFields) = ParseLightContract(backendJson, "backend");

        if (feFields.Count == 0 && beFields.Count == 0)
            return links;

        static string NormalizeKey(string name) => name.Replace("_", "", StringComparison.Ordinal).ToLowerInvariant();

        var beByNorm = beFields
            .GroupBy(f => NormalizeKey(f.Name))
            .ToDictionary(g => g.Key, g => g.First());
        var matchedBackendKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var feField in feFields)
        {
            string norm = NormalizeKey(feField.Name);
            if (beByNorm.TryGetValue(norm, out var beField))
            {
                matchedBackendKeys.Add(norm);
                bool exactSame = string.Equals(feField.Name, beField.Name, StringComparison.Ordinal);
                links.Add(new CrossLanguageLink(
                    feName, feLang, feField.Name,
                    beName, beLang, beField.Name,
                    exactSame ? "CONTRACT_FIELD_MATCH" : "CONTRACT_FIELD_CASE_NORMALIZED_MATCH",
                    BoundaryMatchType.SEMANTIC_DATA_FLOW_MATCH,
                    exactSame ? 0.95 : 0.82,
                    AnalysisMode.PARTIAL_SEMANTIC_ANALYSIS));
            }
            else
            {
                links.Add(new CrossLanguageLink(
                    feName, feLang, feField.Name,
                    beName, beLang, "<MISSING>",
                    "CONTRACT_DRIFT_MISSING_ON_BACKEND",
                    BoundaryMatchType.STRUCTURAL_BOUNDARY_MATCH,
                    0.40,
                    AnalysisMode.PARTIAL_SEMANTIC_ANALYSIS));
            }
        }

        foreach (var beField in beFields)
        {
            string norm = NormalizeKey(beField.Name);
            if (!matchedBackendKeys.Contains(norm))
            {
                links.Add(new CrossLanguageLink(
                    feName, feLang, "<MISSING>",
                    beName, beLang, beField.Name,
                    "CONTRACT_DRIFT_MISSING_ON_FRONTEND",
                    BoundaryMatchType.STRUCTURAL_BOUNDARY_MATCH,
                    0.40,
                    AnalysisMode.PARTIAL_SEMANTIC_ANALYSIS));
            }
        }

        return links;
    }

    private static (string Name, string Lang, List<(string Name, string Type)> Fields) ParseLightContract(string json, string defaultRole)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        string name = TryGetStringProp(root, "name", "modelName", "filePath") ?? defaultRole;
        string lang = TryGetStringProp(root, "language", "lang") ?? (defaultRole == "frontend" ? "typescript" : "csharp");
        var fields = new List<(string Name, string Type)>();

        if (TryGetArrayProp(root, out var arr, "fields", "properties", "symbols"))
        {
            foreach (var elem in arr.EnumerateArray())
            {
                if (elem.ValueKind == JsonValueKind.String)
                {
                    string s = elem.GetString() ?? "";
                    if (!string.IsNullOrWhiteSpace(s)) fields.Add((s, "any"));
                }
                else if (elem.ValueKind == JsonValueKind.Object)
                {
                    string fName = TryGetStringProp(elem, "name", "field", "symbol") ?? "";
                    string fType = TryGetStringProp(elem, "type", "typeAnnotation") ?? "any";
                    if (!string.IsNullOrWhiteSpace(fName)) fields.Add((fName, fType));
                }
            }
        }

        return (name, lang, fields);
    }

    private static string? TryGetStringProp(JsonElement obj, params string[] names)
    {
        if (obj.ValueKind != JsonValueKind.Object) return null;
        foreach (var prop in obj.EnumerateObject())
        {
            if (names.Any(n => prop.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) &&
                prop.Value.ValueKind == JsonValueKind.String)
            {
                return prop.Value.GetString();
            }
        }
        return null;
    }

    private static bool TryGetArrayProp(JsonElement obj, out JsonElement arrayElem, params string[] names)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in obj.EnumerateObject())
            {
                if (names.Any(n => prop.Name.Equals(n, StringComparison.OrdinalIgnoreCase)) &&
                    prop.Value.ValueKind == JsonValueKind.Array)
                {
                    arrayElem = prop.Value;
                    return true;
                }
            }
        }
        arrayElem = default;
        return false;
    }
}
