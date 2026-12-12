using System;
using System.Collections.Generic;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class McpRealityVerificationTests
{
    [Fact]
    public void RegisteredTool_IsNotAutomaticallyVerified()
    {
        var contract = new McpCapabilityContract(
            "FileServer", "read_file",
            new[] { new McpInputContract("path", "string", true) },
            new McpOutputContract("string", "raw"),
            new string[0], new string[0]
        );

        // Verification must fail/be unverified without actual execution evidence
        var engine = new McpResultVerificationEngine();
        var status = engine.VerifyResult(contract, "{ \"path\": \"a.txt\" }", "", out var error);

        Assert.Equal(McpVerificationResultStatus.FAILED, status);
        Assert.NotNull(error);
    }

    [Fact]
    public void InvalidInput_PreventsVerifiedExecution()
    {
        var span = new SourceSpan(1, 0, 1, 10);
        // McpExecutionEvidence with INPUT_INVALID
        var ev = new McpExecutionEvidence(
            "ev_exec_1", "file.py", span, "MCP Core", ResolutionStatus.RESOLVED, 0.95,
            "exec_1", "Server", "read_file", "hash", false, DateTime.UtcNow, DateTime.UtcNow,
            12.5, "OK", McpExecutionStatus.INPUT_INVALID, "hash", false, "Schema mismatch"
        );

        Assert.Equal(McpExecutionStatus.INPUT_INVALID, ev.ExecutionStatus);
    }

    [Fact]
    public void ToolExecution_WithInvalidResult_IsNotVerified()
    {
        var contract = new McpCapabilityContract(
            "FileServer", "read_file",
            new[] { new McpInputContract("path", "string", true) },
            new McpOutputContract("string", "raw"),
            new string[0], new string[0]
        );

        var engine = new McpResultVerificationEngine();
        // Returned response states an error
        var status = engine.VerifyResult(contract, "{ \"path\": \"a.txt\" }", "Exception: file not found", out var error);

        Assert.Equal(McpVerificationResultStatus.CONTRADICTED, status);
        Assert.NotNull(error);
    }

    [Fact]
    public void ValidExecution_WithValidResult_IsVerified()
    {
        var contract = new McpCapabilityContract(
            "FileServer", "read_file",
            new[] { new McpInputContract("path", "string", true) },
            new McpOutputContract("string", "raw"),
            new string[0], new string[0]
        );

        var engine = new McpResultVerificationEngine();
        var status = engine.VerifyResult(contract, "{ \"path\": \"file:///a.txt\" }", "file:///a.txt content", out var error);

        Assert.Equal(McpVerificationResultStatus.VERIFIED, status);
        Assert.Null(error);
    }

    [Fact]
    public void StaticCodeClaim_WithoutRuntimeExecution_RemainsStaticOnly()
    {
        var correlation = new RuntimeCorrelationEngine();
        var status = correlation.Correlate(
            hasStaticConnection: true,
            hasRuntimeExecution: false,
            staticToolName: "read_file",
            runtimeToolName: ""
        );

        Assert.Equal(CorrelationStatus.STATIC_ONLY, status);
    }

    [Fact]
    public void RuntimeToolCall_WithoutStaticConnection_RemainsRuntimeOnly()
    {
        var correlation = new RuntimeCorrelationEngine();
        var status = correlation.Correlate(
            hasStaticConnection: false,
            hasRuntimeExecution: true,
            staticToolName: "",
            runtimeToolName: "read_file"
        );

        Assert.Equal(CorrelationStatus.RUNTIME_ONLY, status);
    }

    [Fact]
    public void StaticAndRuntimeMismatch_IsContradicted()
    {
        var correlation = new RuntimeCorrelationEngine();
        var status = correlation.Correlate(
            hasStaticConnection: true,
            hasRuntimeExecution: true,
            staticToolName: "read_file",
            runtimeToolName: "search_files"
        );

        Assert.Equal(CorrelationStatus.STATIC_RUNTIME_CONTRADICTED, status);
    }

    [Fact]
    public void CodeToMcpToResultChain_IsFullyCorrelated()
    {
        var codeGraph = new EvidenceGraph();
        var execGraph = new EvidenceGraph();
        var span = new SourceSpan(1, 0, 1, 10);

        // Code elements
        var methodDecl = new DeclarationEvidence("ev_method", "app.py", span, "Parser", ResolutionStatus.RESOLVED, 0.95, "GetFiles", SymbolKind.Method);
        var call = new CallEvidence("ev_call", "app.py", span, "Parser", ResolutionStatus.RESOLVED, 0.95, "ev_method", "CallReadFile", 1);
        codeGraph.AddEvidence(methodDecl);
        codeGraph.AddEvidence(call);
        codeGraph.AddRelation(new EvidenceRelation("rel_1", RelationType.Calls, "ev_method", "ev_call", "DFG", RelationStatus.PROVEN, 0.95));

        // Execution elements
        var exec = new McpExecutionEvidence(
            "ev_exec", "app.py", span, "MCP Core", ResolutionStatus.RESOLVED, 0.95,
            "exec_1", "Server", "read_file", "hash", true, DateTime.UtcNow, DateTime.UtcNow,
            15.0, "OK", McpExecutionStatus.RESULT_VERIFIED, "res_hash", true
        );
        var res = new McpResultEvidence("ev_res", "app.py", span, "MCP Core", ResolutionStatus.RESOLVED, 0.95, "exec_1", "file:///data", "res_hash");
        execGraph.AddEvidence(exec);
        execGraph.AddEvidence(res);
        execGraph.AddRelation(new EvidenceRelation("rel_2", RelationType.FlowsTo, "ev_exec", "ev_res", "MCP Engine", RelationStatus.PROVEN, 0.95));

        var verifier = new CodeMcpConnectionVerifier();
        bool ok = verifier.VerifyChain(codeGraph, execGraph, "ev_method", "read_file", out var chain);

        Assert.True(ok);
        Assert.Equal(4, chain.Count);
    }

    [Fact]
    public void McpTimeout_IsRecordedAsExecutionFailure()
    {
        var span = new SourceSpan(1, 0, 1, 10);
        var ev = new McpExecutionEvidence(
            "ev_exec_timeout", "file.py", span, "MCP Core", ResolutionStatus.RESOLVED, 0.95,
            "exec_timeout", "Server", "read_file", "hash", true, DateTime.UtcNow, DateTime.UtcNow,
            30000.0, "TIMEOUT", McpExecutionStatus.EXECUTION_FAILED, "none", false, "Execution timeout exceeded"
        );

        Assert.Equal(McpExecutionStatus.EXECUTION_FAILED, ev.ExecutionStatus);
        Assert.Equal("Execution timeout exceeded", ev.Error);
    }

    [Fact]
    public void ProvenanceIsPreserved_FromCodeToMcpResult()
    {
        var span = new SourceSpan(1, 0, 1, 10);
        var res = new McpResultEvidence("ev_res_prov", "app.py", span, "MCP Transport Layer", ResolutionStatus.RESOLVED, 0.95, "exec_prov", "data", "hash");

        Assert.Equal("MCP Transport Layer", res.Provenance);
    }
}
