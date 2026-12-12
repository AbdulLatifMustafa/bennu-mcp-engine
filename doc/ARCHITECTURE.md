# Bennu Architecture & Analytical Pipeline

**Bennu (`CodexEngine`)** is a local-first .NET 8 (`net8.0-windows`) Model Context Protocol (MCP) server and developer intelligence daemon. Every source inspection executes locally via Microsoft Roslyn, native Tree-sitter grammars (`53` registered languages), deterministic statistical models, and SQLite WAL persistence with zero external API calls.

---

## High-Level Data Flow

```mermaid
flowchart LR
    IDE["AI Client / IDE (Stdio)"] <--> Transport["McpStdioHeaderTransport (NDJSON / Content-Length)"]
    Transport <--> McpServer["MCP Host (34 Tools, 9 Resources, 3 Prompts)"]
    McpServer --> Pipeline["UnifiedIntelligencePipeline"]
    FileWatcher["FileWatcher / GitWatcher (GUI / Daemon Mode)"] --> Pipeline

    Pipeline --> Parsers["Layers 1-3: Roslyn + 53 Tree-sitter Grammars + LSP"]
    Parsers --> Flow["Layers 4-6: DataFlow Taint, Welford Anomaly, Symbolic Constraints"]
    Flow --> Learning["Layers 7-12: Self-Attention, Bayesian, Thompson, Episodic, Temporal, MAML, Committee, HTN, Intent"]
    Learning --> Core["Layers 13-18: KnowledgeGraph, Runtime Correlation, GCN, Cognitive Reasoning, Self-Verification"]

    Pipeline --> Batcher["WriteBatcher (Bounded Channel + SemaphoreSlim)"]
    Batcher --> SQLite[("SQLite WAL (codex.db)")]
```

---

## Subsystem Breakdown

### 1. Adaptive MCP Layer (`src/CodexEngine/Mcp/`)
- **Dual-Mode Transport (`McpStdioHeaderTransport`)**: Inspects the client's first incoming frame via shared `FramingState` (`UseContentLength` / `IsHeaderFramed`). Clients sending newline-delimited JSON receive raw NDJSON replies; LSP-style clients sending `Content-Length` headers receive `Content-Length`-framed replies with payload size bounds enforcement (`16 MB` max).
- **Security & Scoping**: All file-reading or file-writing tools (`analyze_file_deep`, `apply_fix`, `summarize`) normalize input paths against the workspace root using `EnsureWithinProjectRoot`, blocking both `../` traversal and sibling directory prefix bypasses (e.g. `proj_evil` matching `proj`).
- **Diagnostics (`McpSelfVerificationEngine`)**: Runs startup and on-demand DI checks across all core services, live SQLite read/write probes, MCP resource serialization checks, and a dry-run pipeline sweep.

### 2. Polyglot Parsing & Semantic Core (`src/CodexEngine/Parser/`)
- **C# Compiler-Grade Backend (`CSharpSemanticBackend`, `RoslynCodeAnalyzer`)**: Full Roslyn `CSharpSyntaxTree` and `SemanticModel` diagnostics, security pattern scanning (`SEC001`–`SEC004`), and AST-aware record conversions.
- **Native Tree-sitter Runtime (`NativeTreeSitterRuntime`, `TreeSitterGrammarRegistry`)**: Loads `lib/tree-sitter.dll` and language-specific `tree-sitter-<lang>.dll` binaries via `NativeLibrary`, resolving canonical aliases (`shell` -> `bash`, etc.) across `53` registered languages with a `maxDepth = 16` AST walker.
- **Control-Flow & Universal Semantics (`AstToCfg`, `UniversalSemanticEngine`, `DataFlowAnalyzer`)**: Builds basic-block CFGs using exact AST node sets, maintains balanced lexical scopes (`pushedScope` + root container filtering), and tracks intra-procedural taint paths.
- **Persistent LSP Bridge (`PolyglotLspAnalyzer`)**: Supports optional stdio LSP enrichment (`textDocument/didOpen`, `textDocument/didChange`, recursive `DocumentSymbol` extraction) with async `CancellationToken` framing reads, stderr draining, and JSON-RPC request-ID filtering, gracefully degrading to managed semantic token analysis when external language servers are absent.

### 3. Statistical, Bayesian & Cognitive Models (`src/CodexEngine/Learning/`)
- **`DeterministicHash`**: Lock-free 64-bit and 32-bit FNV-1a with SplitMix64 avalanche finalization for all hashing, bucketing, bipolar signs, and reproducible seeding.
- **`AnomalyDetector`**: Combines lock-guarded Welford online variance with Bayesian prior shrinkage and true interpolated Kneser-Ney smoothing tracked over distinct bigram predecessors (`_predecessors`).
- **`BayesianBeliefRevisionEngine` & `ThompsonSamplingLearner`**: Tracks developer style posteriors across sessions using Beta/Gamma conjugate models over thread-safe `Random.Shared`.
- **`CausalInferenceEngine`**: Evaluates Pearl's Do-Calculus $P(Y \mid do(X)) = \sum_z P(Y \mid X, Z) P(Z \mid \text{Effect})$ using confounder marginals isolated per target effect domain (`_effectConfounderCounts`).
- **`SelfAttentionEngine`, `HyperDimensionalCognitiveCompressor` & `CodeGraphAnalyzer`**: Implements full scaled dot-product projection (`Attention(Q, K, V) = softmax(Q·K^T / sqrt(d_k)) · V`) with sinusoidal positional encodings, 64-bit hyper-dimensional signatures with co-occurrence graph entropy, and 2-layer symmetric normalized GCN centrality over thread-safe adjacency snapshots.

### 4. Persistence, Caching & Sentinel (`src/CodexEngine/Persistence/`, `Core/`, `Sentinel/`)
- **Unified SQLite Cache (`UnifiedIntelligencePipeline`, `PipelineLayers`)**: Stores `file_analysis_cache` keyed by `(project_path, file_path, content_hash, analysis_version)` using synchronized `CurrentAnalysisVersion = 3`, reconstructing `SecurityFindings`, `DetectedStylePatterns`, `SemanticEnrichment`, `DataFlowImpact`, `CommitteeDecision`, and `Intent` on cache hits.
- **Channel Persistence (`WriteBatcher`, `Database`)**: Bounded channel (`1,000` capacity, `SingleReader = false`) with `SemaphoreSlim`-serialized batch commits in SQLite WAL mode and synchronous shutdown flushing.
- **Struggle Telemetry (`DebuggingSentinel`)**: Tracks rapid file switching (`60s` window), repeated file reopens (`180s` window), docs/wiki visits, and hash oscillation undo/redo sequences with bounded history pruning.
- **Monorepo Safeguards (`IgnoreFilter`, `ProjectSymbolIndex`, `MemoryPressureMonitor`)**: Filters ignored directories relative to the project root, caps `ProjectSymbolIndex` at `50,000` symbols, and evicts cache pressure automatically under high RAM thresholds.

---

## Verification

- **Automated Suite (`tests/CodexEngine.Tests/`)**: **346 / 346** active tests passing via xUnit and FsCheck (3 legacy excluded files in `CodexEngine.Tests.csproj`: `BenchmarkAnalyzerTest.cs`, `LiveBenchmarkTest.cs`, `LlmProvidersTest.cs`).
- **Live `--stdio` Verification**: Tested end-to-end against `Bennu.exe --stdio` across both `NDJSON` and `Content-Length` framing modes (`initialize`, `tools/list`, `reindex_symbols`, `analyze_file_deep`, `quantum_hyper_compress`).
