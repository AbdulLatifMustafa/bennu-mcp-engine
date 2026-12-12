using System.IO;
using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class BackendRealityAuditTests
{
    [Fact]
    public void TestBackendSemanticRealityAuditor_RunsFullAudit()
    {
        var auditor = new BackendSemanticRealityAuditor();
        var results = auditor.RunAudit();

        Assert.NotEmpty(results);

        var pythonAudit = results.FirstOrDefault(r => r.LanguageId == "python");
        Assert.NotNull(pythonAudit);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", pythonAudit.Classification);

        var tsAudit = results.FirstOrDefault(r => r.LanguageId == "typescript");
        Assert.NotNull(tsAudit);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", tsAudit.Classification);

        var rustAudit = results.FirstOrDefault(r => r.LanguageId == "rust");
        Assert.NotNull(rustAudit);
        Assert.Equal("PARTIAL_SEMANTIC_INTELLIGENCE", rustAudit.Classification);

        var csAudit = results.FirstOrDefault(r => r.LanguageId == "csharp");
        Assert.NotNull(csAudit);
        Assert.Equal("COMPILER_GRADE_SEMANTIC_INTELLIGENCE", csAudit.Classification);
    }

    [Fact]
    public void TestPythonSemanticBackend_RealAssignmentDFGAndTaint()
    {
        var backend = new PythonSemanticBackend();
        string code = @"
def handle_request(user_input: str) -> str:
    cleaned = user_input
    exec(cleaned)
    return cleaned
";
        string filePath = "api.py";
        var dfg = backend.BuildDFG(filePath, code).Value;
        Assert.NotEmpty(dfg.Edges);

        var taint = backend.PerformTaintAnalysis(filePath, code).Value;
        Assert.NotEmpty(taint);
    }

    [Fact]
    public void TestTypeScriptSemanticBackend_RealAssignmentDFGAndTaint()
    {
        var backend = new TypeScriptSemanticBackend();
        string code = @"
function handle(req: string): void {
    const rawVal = req;
    eval(rawVal);
}
";
        string filePath = "api.ts";
        var dfg = backend.BuildDFG(filePath, code).Value;
        Assert.NotEmpty(dfg.Edges);

        var taint = backend.PerformTaintAnalysis(filePath, code).Value;
        Assert.NotEmpty(taint);
    }

    [Fact]
    public void TestRustSemanticBackend_RealAssignmentDFGAndTaint()
    {
        var backend = new RustSemanticBackend();
        string code = @"
fn handle(untrusted: String) {
    let raw_val = untrusted;
    unsafe {
        // execute
    }
}
";
        string filePath = "api.rs";
        var dfg = backend.BuildDFG(filePath, code).Value;
        Assert.NotEmpty(dfg.Edges);

        var taint = backend.PerformTaintAnalysis(filePath, code).Value;
        Assert.NotEmpty(taint);
    }
}
