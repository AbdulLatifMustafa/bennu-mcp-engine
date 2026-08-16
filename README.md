# Bennu Model Context Protocol (MCP) Intelligence Engine

High-Performance Polyglot Code Analysis and Cognitive Reasoning Server for Enterprise AI Coding Environments.

---

## Table of Contents
- [Overview](#overview)
- [System Architecture](#system-architecture)
- [Key Enterprise Capabilities](#key-enterprise-capabilities)
  - [Token Optimization](#1-token-optimization-detaillevel)
  - [Monorepo Scalability & Memory Safeguards](#2-monorepo-scalability--memory-safeguards)
  - [Universal IDE Auto-Configuration](#3-universal-ide-auto-configuration)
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
# Build solution
dotnet build src/CodexEngine/CodexEngine.csproj -c Release

# Execute comprehensive test suite (330 tests)
dotnet test tests/CodexEngine.Tests/CodexEngine.Tests.csproj -c Debug

# Generate production distribution
dotnet publish src/CodexEngine/CodexEngine.csproj -c Release -o publish_out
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
