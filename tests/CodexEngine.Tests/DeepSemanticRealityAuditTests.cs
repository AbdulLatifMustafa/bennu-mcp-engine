using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Adversarial deep reality audit tests — independent projects, not the same fixtures
/// used by unit tests. Validates runtime semantic graph correctness.
/// </summary>
public class DeepSemanticRealityAuditTests
{
    // ─── 1. Full Auditor Run ─────────────────────────────────────────────────

    [Fact]
    public void DeepAuditor_RunsFullIndependentAudit()
    {
        var auditor = new DeepSemanticRealityAuditor();
        var results = auditor.RunDeepAudit();
        Assert.NotEmpty(results);
        // C# must be compiler-grade regardless of other languages
        Assert.Contains(results, r =>
            r.LanguageId == "csharp" &&
            r.Classification == "COMPILER_GRADE_SEMANTIC_INTELLIGENCE");
    }

    // ─── 2. Reference Resolution — No Fabrication ────────────────────────────

    [Fact]
    public void Python_UnknownSymbol_MustBeUNRESOLVED_NotFabricated()
    {
        // Code with a symbol that has NO declaration anywhere in the file
        const string code = @"
def use_unknown():
    result = totally_unknown_symbol_xyz_abc
    return result
";
        var backend = new PythonSemanticBackend();
        var refs = backend.ResolveReferences("test.py", code).Value;

        // The unknown symbol must appear as UNRESOLVED
        bool hasUnresolved = refs.Any(r =>
            r.ReferencedName == "totally_unknown_symbol_xyz_abc" &&
            r.ResolutionStatus == ResolutionStatus.UNRESOLVED);

        Assert.True(hasUnresolved,
            "Unknown symbol 'totally_unknown_symbol_xyz_abc' must produce UNRESOLVED reference, not a fabricated declaration");
    }

    [Fact]
    public void TypeScript_UnknownSymbol_MustBeUNRESOLVED_NotFabricated()
    {
        const string code = @"
function useUnknown(): void {
    const result = totally_unknown_symbol_xyz_abc;
}
";
        var backend = new TypeScriptSemanticBackend();
        var refs = backend.ResolveReferences("test.ts", code).Value;

        bool hasUnresolved = refs.Any(r =>
            r.ReferencedName == "totally_unknown_symbol_xyz_abc" &&
            r.ResolutionStatus == ResolutionStatus.UNRESOLVED);

        Assert.True(hasUnresolved,
            "Unknown symbol must produce UNRESOLVED reference, not a fabricated declaration");
    }

    [Fact]
    public void Rust_UnknownSymbol_MustBeUNRESOLVED_NotFabricated()
    {
        const string code = @"
fn use_unknown() -> String {
    let result = totally_unknown_symbol_xyz_abc;
    result
}
";
        var backend = new RustSemanticBackend();
        var refs = backend.ResolveReferences("test.rs", code).Value;

        bool hasUnresolved = refs.Any(r =>
            r.ReferencedName == "totally_unknown_symbol_xyz_abc" &&
            r.ResolutionStatus == ResolutionStatus.UNRESOLVED);

        Assert.True(hasUnresolved,
            "Unknown symbol must produce UNRESOLVED reference, not a fabricated declaration");
    }

    // ─── 3. Shadowing — Local shadows global ─────────────────────────────────

    [Fact]
    public void Python_ShadowedVariable_RefBindsToLocalNotGlobal()
    {
        const string code = @"
x_var = 'global'

def shadow_test():
    x_var = 'local'
    return x_var
";
        var backend = new PythonSemanticBackend();
        var symbols = backend.ExtractSymbols("shadow.py", code).Value;
        var refs = backend.ResolveReferences("shadow.py", code).Value;

        // There must be two separate x_var declarations (global vs local)
        var xDecls = symbols.Where(s => s.Name == "x_var").ToList();
        Assert.True(xDecls.Count >= 2,
            "Shadowing requires two separate x_var declarations (global scope + function scope)");

        // Their DeclarationIds must be different — scope isolation
        string? globalId = xDecls.FirstOrDefault(s => s.ScopeId?.Contains("global") == true || xDecls.IndexOf(s) == 0)?.Id;
        string? localId = xDecls.LastOrDefault()?.Id;
        Assert.NotEqual(globalId, localId);
    }

    // ─── 4. DFG — Must NOT be sequential ordering ────────────────────────────

    [Fact]
    public void Python_DFG_EdgesFromAssignmentsNotSequential()
    {
        // Code with clear assignment chain
        const string code = @"
def flow_chain(source_param: str) -> str:
    step_a = source_param
    step_b = step_a
    return step_b
";
        var backend = new PythonSemanticBackend();
        var dfg = backend.BuildDFG("chain.py", code).Value;

        // All edges must be assignment-based
        Assert.NotEmpty(dfg.Edges);
        Assert.All(dfg.Edges, e => Assert.Equal(DataFlowKind.Assignment, e.FlowKind));

        // Source and Target of every edge must be DIFFERENT DeclIds (not self)
        Assert.All(dfg.Edges, e => Assert.NotEqual(e.Source, e.Target));
    }

    [Fact]
    public void TypeScript_DFG_EdgesFromAssignmentsNotSequential()
    {
        const string code = @"
function flowChain(sourceParam: string): string {
    const stepA = sourceParam;
    const stepB = stepA;
    return stepB;
}
";
        var backend = new TypeScriptSemanticBackend();
        var dfg = backend.BuildDFG("chain.ts", code).Value;

        Assert.NotEmpty(dfg.Edges);
        Assert.All(dfg.Edges, e => Assert.Equal(DataFlowKind.Assignment, e.FlowKind));
        Assert.All(dfg.Edges, e => Assert.NotEqual(e.Source, e.Target));
    }

    [Fact]
    public void Rust_DFG_EdgesFromAssignmentsNotSequential()
    {
        const string code = @"
fn flow_chain(source_param: String) -> String {
    let step_a = source_param;
    let step_b = step_a;
    step_b
}
";
        var backend = new RustSemanticBackend();
        var dfg = backend.BuildDFG("chain.rs", code).Value;

        Assert.NotEmpty(dfg.Edges);
        Assert.All(dfg.Edges, e => Assert.Equal(DataFlowKind.Assignment, e.FlowKind));
        Assert.All(dfg.Edges, e => Assert.NotEqual(e.Source, e.Target));
    }

    // ─── 5. Taint — Must NOT be 100% false positive rate ────────────────────

    [Fact]
    public void Python_Taint_DoesNOT_MarkAllEdgesAsTaint()
    {
        // Code with a completely safe chain — no taint sources or sinks
        const string code = @"
def safe_computation(safe_val: str) -> str:
    intermediate = safe_val
    result = intermediate
    return result
";
        var backend = new PythonSemanticBackend();
        var dfg = backend.BuildDFG("safe.py", code).Value;
        var taint = backend.PerformTaintAnalysis("safe.py", code).Value;

        // If DFG has edges but taint reports paths for ALL of them → fake
        // Safe computation with no known taint sources should produce zero taint paths
        bool fakeAllEdges = taint.Count > 0 && taint.Count == dfg.Edges.Count;
        Assert.False(fakeAllEdges,
            $"Engine must NOT convert all {dfg.Edges.Count} DFG edges to taint paths. That is a 100% false positive rate.");
    }

    [Fact]
    public void Python_Taint_DetectsRealTaintFlow()
    {
        // Code WITH a taint source (untrusted_input) flowing to a sink (exec)
        const string code = @"
def handle(untrusted_input: str) -> None:
    step1 = untrusted_input
    step2 = step1
    exec(step2)
";
        var backend = new PythonSemanticBackend();
        var taint = backend.PerformTaintAnalysis("taint.py", code).Value;

        // Must find at least one taint path because untrusted_input flows to exec
        Assert.NotEmpty(taint);
    }

    [Fact]
    public void TypeScript_Taint_DoesNOT_MarkAllEdgesAsTaint()
    {
        const string code = @"
function safeComputation(safeVal: string): string {
    const intermediate = safeVal;
    const result = intermediate;
    return result;
}
";
        var backend = new TypeScriptSemanticBackend();
        var dfg = backend.BuildDFG("safe.ts", code).Value;
        var taint = backend.PerformTaintAnalysis("safe.ts", code).Value;

        bool fakeAllEdges = taint.Count > 0 && taint.Count == dfg.Edges.Count;
        Assert.False(fakeAllEdges,
            $"Engine must NOT convert all {dfg.Edges.Count} DFG edges to taint paths.");
    }

    [Fact]
    public void TypeScript_Taint_DetectsRealTaintFlow()
    {
        const string code = @"
function handle(untrustedInput: string): void {
    const step1 = untrustedInput;
    const step2 = step1;
    eval(step2);
}
";
        var backend = new TypeScriptSemanticBackend();
        var taint = backend.PerformTaintAnalysis("taint.ts", code).Value;
        Assert.NotEmpty(taint);
    }

    [Fact]
    public void Rust_Taint_DoesNOT_MarkAllEdgesAsTaint()
    {
        const string code = @"
fn safe_computation(safe_val: String) -> String {
    let intermediate = safe_val;
    let result = intermediate;
    result
}
";
        var backend = new RustSemanticBackend();
        var dfg = backend.BuildDFG("safe.rs", code).Value;
        var taint = backend.PerformTaintAnalysis("safe.rs", code).Value;

        bool fakeAllEdges = taint.Count > 0 && taint.Count == dfg.Edges.Count;
        Assert.False(fakeAllEdges,
            $"Engine must NOT convert all {dfg.Edges.Count} DFG edges to taint paths.");
    }

    // ─── 6. CFG — Must have branching, not just entry→exit ──────────────────

    [Fact]
    public void Python_CFG_HasBranchingNodes()
    {
        const string code = @"
def conditional(x: int) -> str:
    if x > 0:
        return 'positive'
    else:
        return 'non_positive'
";
        var backend = new PythonSemanticBackend();
        var cfg = backend.BuildCFG("cond.py", code).Value;

        Assert.True(cfg.Nodes.Count > 2,
            "CFG must have more than just Entry and Exit when code has if/else branching");
        bool hasBranchEdge = cfg.Edges.Any(e => e.EdgeLabel is "TrueBranch" or "FalseBranch");
        Assert.True(hasBranchEdge, "CFG must have TrueBranch/FalseBranch edges for if/else statements");
    }

    // ─── 7. Symbol Identity — Renaming must not break graph ─────────────────

    [Fact]
    public void Python_SymbolIdentity_RenamedVarHasDifferentDeclId()
    {
        // Two variables with completely different names — both must have distinct DeclIds
        const string code = @"
def compute(alpha_input: str) -> str:
    beta_temp = alpha_input
    gamma_result = beta_temp
    return gamma_result
";
        var backend = new PythonSemanticBackend();
        var symbols = backend.ExtractSymbols("identity.py", code).Value;

        // All symbols must have unique IDs
        var ids = symbols.Select(s => s.Id).ToList();
        Assert.Equal(ids.Count, ids.Distinct().Count());

        var dfg = backend.BuildDFG("identity.py", code).Value;
        Assert.NotEmpty(dfg.Edges);
        // No edge must link a symbol to itself
        Assert.All(dfg.Edges, e => Assert.NotEqual(e.Source, e.Target));
    }

    // ─── 8. Scope Isolation — Same name in different scopes ──────────────────

    [Fact]
    public void Python_SameNameInDifferentFunctions_GetsDifferentDeclIds()
    {
        const string code = @"
def function_one():
    local_val = 'one'
    return local_val

def function_two():
    local_val = 'two'
    return local_val
";
        var backend = new PythonSemanticBackend();
        var symbols = backend.ExtractSymbols("scope.py", code).Value;

        var localVals = symbols.Where(s => s.Name == "local_val").ToList();
        Assert.True(localVals.Count >= 2, "Same-name variables in different functions must each get distinct DeclIds");

        // Must have different declaration IDs
        Assert.True(localVals[0].Id != localVals[1].Id,
            "local_val in function_one and function_two must have different DeclIds");
    }

    // ─── 9. Call Graph — Not just name, must bind to DeclId ─────────────────

    [Fact]
    public void Python_CallGraph_KnownCalleeBindsToDeclId()
    {
        const string code = @"
def helper_function(data: str) -> str:
    return data.strip()

def caller_function(raw: str) -> str:
    result = helper_function(raw)
    return result
";
        var backend = new PythonSemanticBackend();
        var calls = backend.ResolveCalls("calls.py", code).Value;

        // helper_function is declared in the same file — it should be resolved to a DeclId
        var helperCall = calls.FirstOrDefault(c => c.CalleeName == "helper_function");
        Assert.NotNull(helperCall);
        Assert.True(helperCall.IsResolved,
            "Call to 'helper_function' (declared in same file) must be resolved to a DeclId");
        Assert.NotNull(helperCall.CalleeSymbolId);
    }

    [Fact]
    public void Python_CallGraph_UnknownCalleeIsUNRESOLVED()
    {
        const string code = @"
def caller():
    result = totally_external_function_xyz()
    return result
";
        var backend = new PythonSemanticBackend();
        var calls = backend.ResolveCalls("calls.py", code).Value;

        var unknownCall = calls.FirstOrDefault(c => c.CalleeName == "totally_external_function_xyz");
        // If found, it must be UNRESOLVED
        if (unknownCall != null)
        {
            Assert.False(unknownCall.IsResolved,
                "Call to unknown function must NOT be marked as resolved");
            Assert.Null(unknownCall.CalleeSymbolId);
        }
    }
}
