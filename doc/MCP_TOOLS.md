# Bennu MCP Reference (34 Tools · 9 Resources · 3 Prompts)

All tools enforce strict parameter schema `[Description]` metadata, and file-touching tools (`analyze_file_deep`, `apply_fix`, `summarize`) reject paths resolving outside the configured project root (`EnsureWithinProjectRoot`).

---

## MCP Tools (34 Registered)

### 1. Code Analysis & Summarization (3)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `analyze_file_deep` | `filePath`, `codeContent?`, `detailLevel?` (`compact` \| `standard` \| `full`) | Runs the full 18-layer pipeline (AST, DataFlow, Anomalies, Constraints, Bayesian, Committee, Intent) with configurable token granularity and SQLite cache support. |
| `summarize` | `filePath` | Returns a concise 5–10 line summary (`securityFindings`, `stylePatterns`, `symbols`, `resolvedRefs`, `callEdges`, `confidence`, `dataFlowRisk`). |
| `analyze_diff` | `filePath`, `oldContent`, `newContent` | Compares old and new code states, reporting newly introduced/fixed security findings, symbol delta, and confidence delta. |

### 2. Automated Refactoring & Fixes (2)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `apply_fix` | `filePath`, `tendency`, `devScope?`, `writeToDisk?` (default `false`) | Proposes or applies an AST-validated fix (`prefers_record_types`, `convert_var_to_let`, `convert_to_const`, `prefers_fstrings`, `prefers_guard_let`) using dry-run diff preview by default. |
| `fixer_capabilities` | *(none)* | Lists supported fix tendencies and target languages. |

### 3. Developer Memory, Workflows & Causal Learning (7)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `get_tendency_profile` | `scope?` | Returns developer coding tendencies exceeding the statistical noise gate (`confidence >= 20`). |
| `recall` | `dimension`, `scope?` | Queries acceptance probability and observation count for a specific coding dimension. |
| `remember` | `dimension`, `accepted?`, `scope?` | Records a developer acceptance/rejection event into Bayesian memory (`TendencyStore`). |
| `predict_next_file` | `currentFile`, `minConfidence?` | Predicts the next likely edited file using persisted first-order Markov transitions. |
| `mine_workflow_patterns` | `minSupport?` | Mines sequential file-editing patterns (`TemporalPatternMiner` GSP). |
| `get_episodic_memory` | `query` | Searches long-term episodic session summaries matching a file path or scope. |
| `get_causal_effects` | `cause`, `effect` | Evaluates Pearl Do-Calculus $P(\text{Effect} \mid do(\text{Cause}))$ vs raw correlation. |

### 4. Multi-File Graph & Cognitive Reasoning (7)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `trace_cross_language_boundary` | `frontendModelJson`, `backendModelJson` | Links cross-language API/contract calls between serialized `UniversalSemanticModel` payloads. |
| `analyze_multi_file_semantics` | `languageId`, `filePaths`, `fileContents` | Resolves cross-file imports, declarations, and symbol references across multiple files. |
| `simulate_refactoring_cascade` | `targetFile`, `originalCode`, `proposedCode`, `dependentFiles` | Dry-runs compilation and DataFlow impact propagation across dependent files. |
| `inspect_git_changes` | `path?`, `minConfidence?`, `applyFix?` | Audits staged Git diffs against learned developer tendencies with build/rollback safeguards. |
| `reason_over_code_changes` | `filePath`, `codeContent`, `candidateCodes` | Evaluates competing candidate patches via Hopfield attractor energy, Softmax, and MCTS rollouts. |
| `committee_vote` | `proposalId`, `codeContent` | Executes weighted multi-agent committee voting (`SecurityAgent`, `PerformanceAgent`, `ReadabilityAgent`) with a hard security veto gate. |
| `get_gcn_importance` | `limit?` | Ranks top dependency graph nodes using 2-layer symmetric normalized GCN centrality. |

### 5. Reality Audits & Contract Verification (7)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `run_deep_semantic_audit` | *(none)* | Runs adversarial semantic verification across reference, type, call, DFG, and taint analyzers. |
| `run_backend_reality_audit` | *(none)* | Returns capability proofs across Roslyn and polyglot semantic backends. |
| `run_language_reality_audit` | *(none)* | Inspects runtime parser classification and coverage across all 53 registered languages. |
| `run_treesitter_library_reality_audit` | *(none)* | Verifies native `tree-sitter-*.dll` assets, symbol resolution, and live AST nodes on disk. |
| `verify_mcp_result` | `toolName`, `rawOutput`, `inputArguments` | Validates tool output payloads against structured output contracts. |
| `verify_code_mcp_connection` | `codeGraphJson`, `executionGraphJson`, `startMethodId`, `targetToolName` | Verifies static code-to-runtime MCP call chains between evidence graphs. |
| `correlate_runtime_execution` | `hasStaticConnection`, `hasRuntimeExecution`, `staticToolName`, `runtimeToolName` | Correlates static edges with runtime execution observations (`CONFIRMED` / `CONTRADICTED` / etc.). |

### 6. Project Operations, Compression & Diagnostics (7)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `get_project_briefing` | *(none)* | Returns a live `SessionSnapshot` combining active file, tendencies, recent files, and struggles. |
| `quantum_hyper_compress` | `symbols?`, `codeContent?` | Computes 64-bit LSH hyper-vectors, co-occurrence spectral graph entropy, Poincaré radius, and topological clusters. |
| `health_check` | *(none)* | Reports subsystem initialization status, `ProjectSymbolIndex` count, and registered grammar count. |
| `reindex_symbols` | `projectPath?` | Rebuilds `ProjectSymbolIndex` across source files (`TreeSitterPolyglotAnalyzer` synchronous + background pass). |
| `vacuum_database` | *(none)* | Runs SQLite `VACUUM` and `PRAGMA optimize` maintenance. |
| `set_log_level` | `level` (`Debug` \| `Info` \| `Warn` \| `Error`) | Adjusts `EngineLogStream.MinLevel` at runtime. |
| `get_metrics` | *(none)* | Returns per-layer pipeline call counts, latencies, and failure metrics (`MetricsReporter`). |

### 7. MCP Client Sampling Tool (1)
| Tool | Parameters | Description |
| :--- | :--- | :--- |
| `analyze_rejection_pattern` | `filePath?` | Borrows the connected MCP host LLM via `SampleAsync` to diagnose `DebuggingSentinel` struggle/rejection logs (`CodexMcpSampling`). |

---

## MCP Resources (9 URIs)

| URI | MIME Type | Purpose |
| :--- | :--- | :--- |
| `tendencies://project` | `application/json` | Developer tendency profile (`confidence >= 20`, 5s cache). |
| `codex://tendencies` | `application/json` | Alias for `tendencies://project`. |
| `sentinel://struggling` | `application/json` | Active struggle signals recorded over the last 60 minutes. |
| `struggling://active-streak` | `application/json` | Clamped struggle intensity metric and `IsHighStruggle` flag. |
| `cognitive://verdicts` | `application/json` | Active `EngineeringCognitiveCore` claim verdicts in `KnowledgeGraph`. |
| `cognitive://correlated_verdicts` | `application/json` | Runtime-correlated verdicts (`CONFIRMED`, `PROBABLE`, `CONTRADICTED`, `UNPROVEN`). |
| `cognitive://provenance` | `application/json` | Cryptographic provenance chains and integrity checks. |
| `cognitive://code_graph` | `application/json` | Current `CodeGraphAnalyzer` GCN node importance scores and edges. |
| `cognitive://mcp_health` | `application/json` | Live `McpSelfVerificationEngine` diagnostic sweep report. |

---

## MCP Prompts (3)

| Name | Purpose |
| :--- | :--- |
| `session_start` | Injects active `SessionSnapshot`, episodic working memory, and workflow recommendations at session start. |
| `code_review` | Structured multi-layer code review guidance aligned with developer tendencies and struggle history. |
| `compact_start` | Ultra-lightweight (`< 35` tokens) context initializer for minimal token usage. |
