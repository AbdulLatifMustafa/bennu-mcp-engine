using System;
using System.Text.Json;
using CodexEngine.Core.CognitiveState;

namespace CodexEngine.Parser;

public class CognitiveBlackboardBridge
{
    private readonly CognitiveBlackboard _blackboard;

    public CognitiveBlackboardBridge(CognitiveBlackboard blackboard)
    {
        _blackboard = blackboard ?? throw new ArgumentNullException(nameof(blackboard));
    }

    public bool IngestSemanticModel(UniversalSemanticModel model)
    {
        if (model == null) return false;

        string evidenceId = $"evd_{Guid.NewGuid():N}";
        var evidence = new Evidence(
            evidenceId,
            $"{model.Language}SemanticBackend",
            model.FilePath,
            JsonSerializer.Serialize(new { SymbolCount = model.Symbols.Count, ScopeCount = model.Scopes.Count, Language = model.Language }),
            DateTime.UtcNow
        );
        _blackboard.AddEvidence(evidence);

        string obsId = $"obs_{Guid.NewGuid():N}";
        var observation = new Observation(
            obsId,
            evidenceId,
            $"Observed {model.Symbols.Count} symbols and {model.Scopes.Count} scopes in {model.FilePath}",
            0.9,
            DateTime.UtcNow
        );
        _blackboard.AddObservation(observation);

        string factId = $"fact_{Guid.NewGuid():N}";
        var fact = new Fact(
            factId,
            $"{model.Language}_AST_Facts",
            JsonSerializer.Serialize(new { File = model.FilePath, Language = model.Language }),
            1.0,
            DateTime.UtcNow
        );
        _blackboard.AddFact(fact);

        return true;
    }
}
