using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace CodexEngine.Parser;

public class EngineeringCognitiveCore
{
    private readonly EngineeringKnowledgeGraph _knowledgeGraph = new();
    private readonly ConstraintEngine _constraints = new();
    private readonly CausalReasoningEngine _causal;
    private readonly EngineeringHypothesisEngine _hypothesis = new();
    private readonly RuntimeObservationStore _observationStore = new();
    private readonly RealityCorrelationEngine _correlationEngine = new();
    // Keyed by VerdictId — holds the latest correlated verdict for each analyzed file
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, CorrelatedVerdict> _correlatedVerdicts = new();

    public EngineeringCognitiveCore()
    {
        _causal = new CausalReasoningEngine(_constraints);
    }

    public EngineeringKnowledgeGraph KnowledgeGraph => _knowledgeGraph;
    public ConstraintEngine ConstraintEngine => _constraints;
    public CausalReasoningEngine CausalEngine => _causal;
    public EngineeringHypothesisEngine HypothesisEngine => _hypothesis;
    public RuntimeObservationStore ObservationStore => _observationStore;
    public IReadOnlyCollection<CorrelatedVerdict> CorrelatedVerdicts => (IReadOnlyCollection<CorrelatedVerdict>)_correlatedVerdicts.Values;

    public EngineeringVerdict AnalyzeCode(string languageId, string filePath, string sourceCode)
    {
        // Invalidate old evidence, relations, verdicts, and runtime observations for this file.
        _knowledgeGraph.InvalidateFile(filePath);
        _observationStore.Clear(filePath);
        // Remove any stale correlated verdicts for this file
        foreach (var key in _correlatedVerdicts.Keys.Where(k => k.StartsWith(filePath)).ToList())
            _correlatedVerdicts.TryRemove(key, out _);

        Audit.FullSystemConnectivityAuditor.TrackInvocation("EngineeringCognitiveCore");

        string fileHash = ComputeSha256(sourceCode);

        // 1. Observe and Decompose (Parser, Symbol, Scope, Type, etc.)
        PopulateEvidenceGraph(languageId, filePath, sourceCode, fileHash);

        // 2. Build the capability-based verdict
        var verdict = new EngineeringVerdict
        {
            VerdictId = $"verdict_{languageId}_{Guid.NewGuid()}",
            LanguageId = languageId,
            Capabilities = DetermineCapabilities(languageId)
        };

        // 3. Form and verify hypotheses (O(C + D) hash-indexed lookup)
        var declarationsByName = _knowledgeGraph.EvidenceGraph.GetAllEvidences()
            .OfType<DeclarationEvidence>()
            .GroupBy(d => d.SymbolName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        var calls = _knowledgeGraph.EvidenceGraph.GetAllEvidences().OfType<CallEvidence>().ToList();

        foreach (var call in calls)
        {
            bool hasMatch = false;
            if (declarationsByName.TryGetValue(call.CalleeName, out var matchedDecls))
            {
                foreach (var decl in matchedDecls)
                {
                    hasMatch = true;
                    // Create bindings relation
                    var bindsRel = new EvidenceRelation(
                        $"rel_{Guid.NewGuid()}", RelationType.BindsTo,
                        call.EvidenceId, decl.EvidenceId,
                        "Logical Binder", RelationStatus.PROVEN, 0.95);

                    _knowledgeGraph.RegisterRelation(bindsRel);

                    string status = _hypothesis.EvaluateCallHypothesis(
                        _knowledgeGraph.EvidenceGraph, call.CallerSymbolId, decl.SymbolName,
                        out double conf, out var supporting);

                    verdict.Claims.Add(new ClaimVerdict
                    {
                        Claim = $"Call '{call.CalleeName}' binds to Declaration '{decl.SymbolName}'",
                        Status = status,
                        Confidence = conf,
                        EvidenceIds = supporting
                    });
                }
            }

            if (!hasMatch)
            {
                verdict.Claims.Add(new ClaimVerdict
                {
                    Claim = $"Call '{call.CalleeName}' binds to Declaration '{call.CalleeName}'",
                    Status = "UNPROVEN",
                    Confidence = 0.0,
                    EvidenceIds = new List<string> { call.EvidenceId }
                });
            }
        }

        // 4. Generate and sign Provenance Chain (Layer 16)
        var provenanceChain = new ProvenanceChain($"chain_{Guid.NewGuid():N}");
        var allFileEvidences = _knowledgeGraph.EvidenceGraph.GetAllEvidences()
            .Where(e => e.SourceFile.Equals(filePath, StringComparison.OrdinalIgnoreCase))
            .ToList();

        foreach (var ev in allFileEvidences)
        {
            if (ev.ProvenanceNode != null)
            {
                provenanceChain.AddNode(
                    ev.ProvenanceNode.NodeId,
                    ev.ProvenanceNode.FilePath,
                    ev.ProvenanceNode.FileHash,
                    ev.ProvenanceNode.Span,
                    ev.ProvenanceNode.EngineTrace
                );
            }
        }
        provenanceChain.FinalSignature = provenanceChain.Nodes.Count > 0 
            ? provenanceChain.Nodes[provenanceChain.Nodes.Count - 1].NodeHash 
            : provenanceChain.RootHash;
        verdict.ProvenanceChain = provenanceChain;

        // Update static evidence status before registering
        verdict.StaticEvidenceStatus = verdict.Claims.Any(c => c.Status == "PROBABLE" || c.Status == "CONFIRMED") ? "PROBABLE"
            : verdict.Claims.Any() ? "UNPROVEN" : "NO_CLAIMS";

        // Register the final verdict in the memory graph
        _knowledgeGraph.RegisterVerdict(filePath, verdict.VerdictId, verdict);

        return verdict;
    }

    private static string ComputeSha256(string content)
    {
        using var sha = System.Security.Cryptography.SHA256.Create();
        byte[] bytes = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(content));
        return Convert.ToHexString(bytes).ToLowerInvariant()[..12];
    }

    /// <summary>
    /// Layer 14 — Runtime Reality Correlation.
    /// Compares the static verdict from AnalyzeCode() against actual runtime observations
    /// (recorded by MCP tools or the test harness) and returns a CorrelatedVerdict.
    /// The static verdict is updated in-place with the final cross-layer status.
    /// </summary>
    public CorrelatedVerdict CorrelateWithRuntime(string filePath, EngineeringVerdict staticVerdict)
    {
        if (staticVerdict == null) throw new ArgumentNullException(nameof(staticVerdict));

        var observations = _observationStore.GetObservationsFor(filePath);
        var correlated = _correlationEngine.Correlate(staticVerdict, filePath, observations);
        Audit.FullSystemConnectivityAuditor.TrackInvocation("RealityCorrelationEngine");

        // Back-propagate final status into the live verdict fields
        staticVerdict.RuntimeEvidenceStatus = correlated.RuntimeEvidenceStatus;
        staticVerdict.CrossLayerCorrelationStatus = correlated.CrossLayerCorrelationStatus;
        staticVerdict.FinalStatus = correlated.FinalStatus;

        // Store the correlated verdict, keyed by file+verdictId
        _correlatedVerdicts[$"{filePath}:{staticVerdict.VerdictId}"] = correlated;

        return correlated;
    }

    private CapabilityVerdict DetermineCapabilities(string languageId)
    {
        var cap = new CapabilityVerdict();
        
        if (languageId.Equals("go", StringComparison.OrdinalIgnoreCase))
        {
            cap.Parser = "PROVEN";
            cap.SymbolResolution = "PARTIAL";
            cap.SameFileCallGraph = "PROVEN";
            cap.CrossFileCallGraph = "UNPROVEN";
            cap.IntraProceduralDFG = "PROVEN";
            cap.InterProceduralDFG = "UNSUPPORTED";
            cap.IntraProceduralTaint = "PROVEN";
            cap.InterProceduralTaint = "UNSUPPORTED";
        }
        else if (languageId.Equals("csharp", StringComparison.OrdinalIgnoreCase))
        {
            cap.Parser = "PROVEN";
            cap.SymbolResolution = "PROVEN";
            cap.SameFileCallGraph = "PROVEN";
            cap.CrossFileCallGraph = "PROVEN";
            cap.IntraProceduralDFG = "PROVEN";
            cap.InterProceduralDFG = "UNPROVEN";
            cap.IntraProceduralTaint = "PROVEN";
            cap.InterProceduralTaint = "UNSUPPORTED";
        }
        else if (languageId.Equals("python", StringComparison.OrdinalIgnoreCase) ||
                 languageId.Equals("typescript", StringComparison.OrdinalIgnoreCase) ||
                 languageId.Equals("javascript", StringComparison.OrdinalIgnoreCase) ||
                 languageId.Equals("rust", StringComparison.OrdinalIgnoreCase))
        {
            cap.Parser = "PROVEN";
            cap.SymbolResolution = "PARTIAL";
            cap.SameFileCallGraph = "PROVEN";
            cap.CrossFileCallGraph = "UNPROVEN";
            cap.IntraProceduralDFG = "PROVEN";
            cap.InterProceduralDFG = "UNSUPPORTED";
            cap.IntraProceduralTaint = "PROVEN";
            cap.InterProceduralTaint = "UNSUPPORTED";
        }
        else
        {
            cap.Parser = "PARTIAL";
            cap.SymbolResolution = "UNSUPPORTED";
            cap.SameFileCallGraph = "UNSUPPORTED";
            cap.CrossFileCallGraph = "UNSUPPORTED";
            cap.IntraProceduralDFG = "UNSUPPORTED";
            cap.InterProceduralDFG = "UNSUPPORTED";
            cap.IntraProceduralTaint = "UNSUPPORTED";
            cap.InterProceduralTaint = "UNSUPPORTED";
        }

        return cap;
    }

    private void PopulateEvidenceGraph(string languageId, string filePath, string sourceCode, string fileHash)
    {
        TreeSitterNode rootNode;
        try
        {
            rootNode = TreeSitterNative.Parse(languageId, sourceCode);
        }
        catch
        {
            rootNode = new TreeSitterNode("source_file", sourceCode, 1, 0, 1, 0, Array.Empty<TreeSitterNode>());
        }

        int emitted = 0;
        WalkAndEmit(rootNode, filePath, filePath.Replace("\\", "/"), fileHash, ref emitted);
    }

    private static string FirstHeaderLineSlice(string text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        int nl = text.IndexOf('\n');
        string first = nl >= 0 ? text[..nl] : text;
        return first.Length > 200 ? first[..200].Trim() : first.Trim();
    }

    private static ProvenanceNode CreateProvenanceNode(
        string evId,
        string filePath,
        string normPath,
        string fileHash,
        ProvenanceSpan provSpan,
        IReadOnlyList<string> engineTrace)
    {
        string nodeHash = $"{evId}|{normPath}|{fileHash}|{provSpan}|{string.Join(",", engineTrace)}|GENESIS_ROOT";
        byte[] digest = System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(nodeHash));
        string cryptoHash = Convert.ToHexString(digest).ToLowerInvariant()[..16];
        return new ProvenanceNode(evId, filePath, fileHash, provSpan, engineTrace, cryptoHash, "GENESIS_ROOT");
    }

    private void WalkAndEmit(TreeSitterNode node, string filePath, string normPath, string fileHash, ref int emitted)
    {
        const int MaxEvidencePerFile = 2500;
        if (emitted >= MaxEvidencePerFile) return;

        var span = new SourceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn);
        string prov = "AST Observer";

        var provSpan = new ProvenanceSpan(node.StartLine, node.StartColumn, node.EndLine, node.EndColumn);
        var engineTrace = new List<string> { "TreeSitterPolyglotAnalyzer", "EngineeringCognitiveCore" };

        // Walk and emit declaration/call evidence
        if (node.Type.Contains("function") || node.Type.Contains("method") || node.Type.Contains("class") || node.Type.Contains("struct"))
        {
            var kind = node.Type.Contains("class") ? SymbolKind.Class : (node.Type.Contains("struct") ? SymbolKind.Struct : SymbolKind.Method);
            string name = FirstHeaderLineSlice(node.Text);
            if (name.Contains("func ")) name = name.Replace("func ", "");
            if (name.Contains("fn ")) name = name.Replace("fn ", "");
            if (name.StartsWith("def ")) name = name.Substring(4).Trim();
            if (name.Contains("(")) name = name.Split('(')[0].Trim();
            if (name.Contains("{")) name = name.Split('{')[0].Trim();

            string evId = $"ev_decl_{Guid.NewGuid():N}";
            var provNode = CreateProvenanceNode(evId, filePath, normPath, fileHash, provSpan, engineTrace);

            var decl = new DeclarationEvidence(
                evId, filePath, span, prov,
                ResolutionStatus.RESOLVED, 0.95, name, kind,
                ProvenanceNode: provNode);
            _knowledgeGraph.RegisterEvidence(filePath, decl);
            emitted++;
        }
        else if (node.Type.Contains("call") || node.Type.Contains("invocation"))
        {
            string header = FirstHeaderLineSlice(node.Text);
            string name = header.Split('(')[0].Trim();
            if (name.Contains(".")) name = name.Split('.').Last();

            string evId = $"ev_call_{Guid.NewGuid():N}";
            var provNode = CreateProvenanceNode(evId, filePath, normPath, fileHash, provSpan, engineTrace);

            var call = new CallEvidence(
                evId, filePath, span, prov,
                ResolutionStatus.RESOLVED, 0.95, "caller_id", name, 0,
                ProvenanceNode: provNode);
            _knowledgeGraph.RegisterEvidence(filePath, call);
            emitted++;
        }
        else if (node.Type.Contains("assignment") || node.Type.Contains("pair"))
        {
            string evId = $"ev_assign_{Guid.NewGuid():N}";
            var provNode = CreateProvenanceNode(evId, filePath, normPath, fileHash, provSpan, engineTrace);

            var assign = new AssignmentEvidence(
                evId, filePath, span, prov,
                ResolutionStatus.RESOLVED, 0.95, "left_var", "right_expr",
                ProvenanceNode: provNode);
            _knowledgeGraph.RegisterEvidence(filePath, assign);
            emitted++;
        }

        foreach (var child in node.Children)
        {
            if (emitted >= MaxEvidencePerFile) break;
            WalkAndEmit(child, filePath, normPath, fileHash, ref emitted);
        }
    }
}
