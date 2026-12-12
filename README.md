# Bennu Model Context Protocol (MCP) Intelligence Engine

High-Performance Polyglot Code Analysis and Cognitive Reasoning Server for Enterprise AI Coding Environments.

---

## Table of Contents
- [Overview](#overview)
- [Recent Updates (Release Notes)](#recent-updates-release-notes)
- [System Architecture](#system-architecture)
- [Key Enterprise Capabilities](#key-enterprise-capabilities)
  - [Token Optimization](#1-token-optimization-detaillevel)
  - [Monorepo Scalability & Memory Safeguards](#2-monorepo-scalability--memory-safeguards)
  - [Universal IDE Auto-Configuration](#3-universal-ide-auto-configuration)
  - [Adaptive MCP Transport & Tool Surface](#4-adaptive-mcp-transport--tool-surface)
- [Quick Start & IDE Integration](#quick-start--ide-integration)
- [Build & Verification](#build--verification)
- [Arabic Overview (نظرة عامة باللغة العربية)](#نظرة-عامة-باللغة-العربية)
- [Support and Sponsorship](#support-and-sponsorship)
- [License](#license)

---

## Overview

Bennu is a self-contained, enterprise-grade Model Context Protocol (MCP) server engineered in C# (.NET 8). Designed to interface directly with leading AI coding assistants and IDEs (including Google Antigravity, Cursor, Claude Desktop, Visual Studio Code, Windsurf, JetBrains, and Zed), Bennu replaces unstructured, token-heavy codebase reads with deterministic AST analysis, data-flow taint tracking, and cognitive reasoning.

By executing static analysis, reality correlation, and statistical learning locally, Bennu offloads complex reasoning from Large Language Models (LLMs), drastically reducing API token costs while eliminating hallucinations related to code structure and call bindings.

---

## Recent Updates (Release Notes)

> **v1.1 Core Reliability, Algorithmic & MCP Protocol Upgrade** — Comprehensive mathematical, semantic, concurrency, and protocol hardening verified across **346 / 346** automated tests and live `--stdio` sessions.

- **Deterministic Hashing & Statistical Learning (`CodexEngine.Core`, `CodexEngine.Learning`)**:
  - Added [`DeterministicHash`](src/CodexEngine/Core/DeterministicHash.cs) (64-bit/32-bit FNV-1a + SplitMix64 avalanche) replacing process-randomized `GetHashCode()` and overflow-prone `Math.Abs(int.MinValue)` indexing across embeddings, clustering, vector hashing, and Hopfield/MCTS seeding.
  - Upgraded `AnomalyDetector` with thread-safe Welford online updates and Bayesian prior shrinkage (`MinPosteriorStd = 0.02`) to eliminate false positives on clean code, alongside true interpolated Kneser-Ney continuation probabilities tracked via distinct predecessors (`_predecessors`).
  - Corrected `BayesianBeliefRevisionEngine` mismatch likelihood handling, isolated `CausalInferenceEngine` confounder marginals per effect domain (`_effectConfounderCounts`), switched `ThompsonSamplingLearner` to lock-free `Random.Shared` with finite/NaN guards, completed `Attention(Q, K, V) = softmax(Q·K^T / sqrt(d_k)) · V` output projection with sinusoidal positional encoding in `SelfAttentionEngine`, removed the synthetic `96.5%` compression floor in `HyperDimensionalCognitiveCompressor` in favor of co-occurrence graph entropy, upgraded `LocalVectorSemanticCache` to 64-dim signed unigram+bigram hashing, and hardened `CodeGraphAnalyzer` with thread-safe snapshots and 2-layer symmetric normalized GCN propagation.
- **AST, CFG, Semantic Scoping & LSP Stability (`CodexEngine.Parser`, `CodexEngine.Watcher`)**:
  - Replaced substring matching in `AstToCfg` with exact branch/loop/call node sets and fixed `UniversalSemanticEngine` scope stack push/pop symmetry (`pushedScope` + root container exclusion).
  - Increased native Tree-sitter AST walk depth (`maxDepth: 16`), added canonical language aliases (`shell` → `bash`, etc.) while keeping all 53 registered grammars, fixed `PythonAstParser` (`==`) false assignments and `ExpertLanguageAdapters` multi-line `/* ... */` comment state, fixed `IntelligentFixer` Python f-string conversion (`FixProposalContext`) and strict AST validation, and upgraded `PolyglotLspAnalyzer` with async `CancellationToken` framing reads, stderr draining, JSON-RPC request ID matching, and `textDocument/didChange` updates.
- **Pipeline Caching, Concurrency & MCP Security (`CodexEngine.Persistence`, `CodexEngine.Sentinel`, `CodexEngine.Mcp`)**:
  - Aligned SQLite analysis cache read/write versioning (`CurrentAnalysisVersion = 3`) in `UnifiedIntelligencePipeline` / `PipelineLayers` and restored `DataFlowImpact`, `CommitteeDecision`, and `Intent` on cache hits with UTC `RoundtripKind` timestamps.
  - Made `WriteBatcher` concurrent-flush safe (`SingleReader = false` + `SemaphoreSlim`), fixed `DebuggingSentinel` `RepeatedReopen` 180s window lookup and pruning, restricted `IgnoreFilter` default directory matching to project-relative segments, and handled `AbandonedMutexException` in `EngineLogStream`.
  - Exposed all **34** MCP tools (`33` in `CodexMcpTools` + `1` in `CodexMcpSampling`) with complete parameter descriptions, enforced sibling-prefix-safe `EnsureWithinProjectRoot` path-traversal guards across `AnalyzeFileDeep`, `ApplyFix`, and `Summarize`, fixed `ReindexSymbols` argument ordering, implemented client-adaptive `NDJSON` / `Content-Length` stdio framing in `McpStdioHeaderTransport`, wired missing DI singletons in `Program.cs`, and fixed relative project paths in `doc/CodexEngine.sln`.

---

## System Architecture

Bennu processes source code through a modular 18-layer analytical pipeline:

```mermaid
graph TD
    A[Source File Event] --> B[Layers 1-2: Roslyn & 53 Polyglot Tree-Sitter Parsers]
    B --> C[Layer 3: Inter-procedural DataFlow & Taint Tracker]
    C --> D[Layer 4: Anomaly Detection Engine]
    D --> E[Layer 5: Symbolic Constraint Verifier]
    E --> F[Layer 6: Spatial Self-Attention Mechanism]
    F --> G[Layer 7: Bayesian Belief Revision]
    G --> H[Layer 8: Episodic Working Memory]
    H --> I[Layer 9: Meta-Learning Adaptation]
    I --> J[Layer 10: Multi-Agent Committee Consensus]
    J --> K[Layer 11: Developer Intent Classifier]
    K --> L[Layer 12: Thompson Sampling Policy Engine]
    L --> M[Layer 13: Polyglot Semantic Graph & Call Hierarchy]
    M --> N[Layer 14: Runtime Reality Correlation]
    N --> O[Layer 15: Cross-Layer Epistemology Validation]
    O --> P[Layer 16: Cryptographic Provenance Ledger]
    P --> Q[Layer 17: Hopfield Energy & MCTS Simulation]
    Q --> R[Layer 18: Predictive Coding & InfoNCE Contrastive Loss]
```

---

## Key Enterprise Capabilities

### 1. Token Optimization (`detailLevel`)
Bennu provides structured responses tailored to client model capacity via the `detailLevel` parameter:
- **`compact`**: Emits a targeted diagnostic payload (critical security findings, risk index, committee decision, and primary declarations), saving **over 85% of token consumption** on smaller or local LLMs.
- **`standard`**: Balanced 12-layer structured overview (default).
- **`full`**: Exhaustive 18-layer diagnostic report including proof chains and energy scores.

### 2. Monorepo Scalability & Memory Safeguards
- **Automated Directory Filtering**: Ignores build outputs, package managers, and virtual environments (`node_modules`, `target`, `vendor`, `dist`, `bin`, `obj`, `.next`, `venv`, `coverage`).
- **Memory Ceiling**: Enforces an active memory cap of 50,000 indexed symbols/files, maintaining **0% idle CPU** and a resident memory profile **under 150MB**.

### 3. Universal IDE Auto-Configuration
Single-command injection of MCP server parameters into existing workspace configurations across all major editors on the market.

### 4. Adaptive MCP Transport & Tool Surface
- **Dual-Mode Stdio Framing**: `McpStdioHeaderTransport` dynamically mirrors each client's incoming JSON-RPC framing — emitting clean newline-delimited JSON (`NDJSON`) for standard MCP clients and `Content-Length` headers for LSP-framed clients.
- **34 Registered MCP Tools + 9 Resources + 3 Prompts**: Exposes polyglot analysis, symbol indexing, diff impact, AST-aware dry-run fixes, statistical memory, and runtime reality audits with strict project-root path-traversal protection (`EnsureWithinProjectRoot`).

---

## Quick Start & IDE Integration

### Universal Setup
Configure all installed IDE environments simultaneously:
```powershell
.\publish_out\Bennu.exe --setup-all
```

### Targeted Setup Commands
```powershell
.\publish_out\Bennu.exe --setup-antigravity  # Google Antigravity (AGY)
.\publish_out\Bennu.exe --setup-claude       # Claude Desktop
.\publish_out\Bennu.exe --setup-cursor       # Cursor Editor
.\publish_out\Bennu.exe --setup-vscode       # Visual Studio Code (.vscode/mcp.json)
.\publish_out\Bennu.exe --setup-windsurf     # Windsurf (Codeium)
.\publish_out\Bennu.exe --setup-roo          # Roo Code / Cline
.\publish_out\Bennu.exe --setup-zed          # Zed Editor
.\publish_out\Bennu.exe --setup-continue     # Continue.dev
.\publish_out\Bennu.exe --setup-jetbrains    # JetBrains IDEs (.idea/mcp.json)
```

---

## Build & Verification

### Requirements
- .NET 8.0 SDK

### Commands
```powershell
# Build core MCP server & GUI host
dotnet build src/CodexEngine/CodexEngine.csproj -c Release

# Execute comprehensive test suite when the local tests/ workspace is present (346 tests)
dotnet test doc/CodexEngine.sln -c Debug

# Generate production distribution (or run .\publish.ps1 to bundle all 54 native Tree-sitter DLLs under lib/)
dotnet publish src/CodexEngine/CodexEngine.csproj -c Release -o publish_out
Copy-Item -Path .\lib -Destination .\publish_out\lib -Recurse -Force
```

---

## نظرة عامة باللغة العربية

### الملخص التنفيذي
محرك **Bennu** هو خادم بروتوكول سياق النماذج (Model Context Protocol - MCP) عالي الكفاءة، مبني بلغة C# (.NET 8) لبيئات العمل الاحترافية والمؤسسية. يهدف المحرك إلى ربط مساعدي البرمجة بالذكاء الاصطناعي ببنية الكود المصدري عبر معالجة ثابتة ورياضية دقيقة.

### المميزات الأساسية:
1. **ترشيد استهلاك الـ Tokens**: يتيح خيار `detailLevel: "compact"` تقليص حجم البيانات بنسبة تفوق **85%**، مما يقلل تكاليف استخدام النماذج ويزيد سرعة الاستجابة.
2. **استقرار الأداء في المشاريع الضخمة**: يتجاهل المحرك مجلدات البناء والحزم تلقائياً ويضع سقفاً للأداء يضمن استهلاك معالج **0%** في وضع الخمول وذاكرة **أقل من 150MB**.
3. **الضبط الآلي بنقرة واحدة**: يتعرف المحرك على بيئات التطوير المثبتة (Google Antigravity, Cursor, VS Code, Claude Desktop, Windsurf, JetBrains) ويقوم بحقن إعدادات السيرفر تلقائياً بأمر واحد (`--setup-all`).

---

## Support and Sponsorship

Contributions and sponsorships to support maintenance and continuous feature development can be directed to:

| Channel / Gateway | Address / ID | Network |
| :--- | :--- | :--- |
| **USDT** | `TTRtrJg18D6uDjZvb1SsmmQLiP2LzzB37u` | TRC20 (TRON) |
| **Binance Pay ID** | `457882565` | Binance |

---

## License

This project is licensed under the terms of the [MIT License](LICENSE).
