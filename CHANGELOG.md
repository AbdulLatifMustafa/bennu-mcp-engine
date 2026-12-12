# Changelog

All notable changes to the **Bennu MCP Intelligence Engine** are documented in this file.

The format follows [Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

---

## [1.1.0] — 2026-12-12

### Added
- **Deterministic Hashing (`CodexEngine.Core.DeterministicHash`)**: Thread-safe 64-bit/32-bit FNV-1a with SplitMix64 avalanche (`Fnv1a64`, `Fnv1a32`, `BucketIndex`, `SignedUnit`, `UnitInterval`) eliminating process-randomized `GetHashCode()` usage and `Math.Abs(int.MinValue)` overflow risks.
- **Full MCP Tool Discovery**: Exposed all 9 remaining audit and boundary tools with `[McpServerTool]` attributes and complete parameter `[Description]` metadata (**34 total MCP tools**: 33 in `CodexMcpTools` + 1 in `CodexMcpSampling`).
- **Root Solution, CI & License**: Added root `CodexEngine.sln`, standard `MIT` `LICENSE`, GitHub Actions CI/artifact workflow (`.github/workflows/ci.yml`), `CONTRIBUTING.md`, `CHANGELOG.md`, `doc/ARCHITECTURE.md`, and comprehensive `doc/MCP_TOOLS.md`.
- **Regression & Property Verification**: Added `AlgorithmAndLayerRegressionTests` bringing the active automated suite to **346 passing tests**.

### Changed & Fixed
- **Statistical & Cognitive Algorithms**:
  - `AnomalyDetector`: Replaced sum-of-squares updates with lock-guarded Welford online variance and Bayesian prior shrinkage (`MinPosteriorStd = 0.02`), prevented false anomaly/struggle alerts on clean C# files, and implemented interpolated Kneser-Ney smoothing using distinct predecessor sets (`_predecessors`) without artificial probability clamping.
  - `BayesianBeliefRevisionEngine`: Incorporated both `likelihoodGivenMatch` and `likelihoodGivenMismatch` symmetrically under `_beliefLock`.
  - `CausalInferenceEngine`: Scoped confounder marginals per target `Effect` domain (`_effectConfounderCounts`) with case-insensitive triplet comparison.
  - `ThompsonSamplingLearner`: Switched to lock-free `Random.Shared` with finite bounds and NaN-safe Gamma sampling.
  - `SelfAttentionEngine`: Computed full `Attention(Q, K, V) = softmax(Q·K^T / sqrt(d_k)) · V` projections with deterministic embeddings and sinusoidal positional encodings.
  - `HyperDimensionalCognitiveCompressor`: Replaced synthetic degree progression and the hardcoded `96.5%` floor with co-occurrence graph entropy and honest compression ratios.
  - `LocalVectorSemanticCache`: Upgraded embeddings to 64-dimensional signed unigram + bigram feature hashing.
  - `CodeGraphAnalyzer`: Added lock-protected snapshots during `AnalyzeGraph()`, reverse-edge cleanup on eviction, self-loop filtering in density math, and 2-layer symmetric normalized GCN message passing.
  - Normalized comparer/determinism behavior across `ConfidenceCalibrator`, `TendencyStore`, `MarkovBehavior`, `CognitiveReasoningEngine`, and `MultiAgentCommitteeReasoner` (deduplicated overlapping findings).
- **AST, CFG, Semantic Engine & LSP Parsing**:
  - `AstToCfg`: Replaced substring checks (`Contains("if")`/`Contains("for")`) with exact AST branch/loop/call sets.
  - `UniversalSemanticEngine`: Fixed scope-stack push/pop asymmetry via local `pushedScope` tracking and excluded root container nodes (`module`, `program`, etc.) and keywords from synthetic declaration generation.
  - `NativeTreeSitterRuntime`, `TreeSitterGrammarRegistry` & `TreeSitterNative`: Increased AST traversal `maxDepth` from `6` to `16`, added canonical language aliases (`shell` -> `bash`, etc.) while keeping 53 registered languages, and classified verified native ASTs accurately.
  - Fixed equality (`==`) assignment false positives in `PythonAstParser`, multi-line `/* ... */` block-comment tracking in `ExpertLanguageAdapters`, `Assembly.Location` resolution in `CSharpSemanticBackend`, Python f-string conversion + `FixProposalContext` strong typing + AST `ERROR` checking in `IntelligentFixer`, and async cancellation / stderr drain / JSON-RPC ID matching / `didChange` support in `PolyglotLspAnalyzer`.
- **Caching, Persistence, Concurrency & MCP Security**:
  - Aligned `UnifiedIntelligencePipeline` and `PipelineLayers` cache versioning (`CurrentAnalysisVersion = 3`), restored `DataFlowImpact`, `CommitteeDecision`, and `Intent` on cache hits, and parsed timestamps with `DateTimeStyles.RoundtripKind`.
  - Fixed `WriteBatcher` concurrent channel readers (`SingleReader = false` + `SemaphoreSlim`), fixed `DebuggingSentinel` `RepeatedReopen` 180s window lookup + history pruning, scoped `IgnoreFilter` default directories to project-relative segments, and handled `AbandonedMutexException` in `EngineLogStream`.
  - Enforced sibling-prefix-safe `EnsureWithinProjectRoot` guards across `AnalyzeFileDeep`, `ApplyFix`, and `Summarize`, fixed `ReindexSymbols` argument ordering, updated `McpStdioHeaderTransport` for client-adaptive `NDJSON` / `Content-Length` framing with length bounds validation, wired all DI singletons in `Program.cs`, and redirected generated auditor reports into `reports/` so the git root stays clean.

---

## [1.0.0] — 2026-08-16

### Added
- Initial release of Bennu MCP Intelligence Engine (`net8.0-windows`): 18-layer analytical pipeline, Roslyn + 53 Tree-sitter language adapters, SQLite WAL persistence, `IdeConfigurator` 1-click editor setup (`--setup-all`), `detailLevel` token-optimization modes (`compact`, `standard`, `full`), `ProjectSymbolIndex` 50,000-symbol monorepo cap, and WPF monitoring dashboard.
