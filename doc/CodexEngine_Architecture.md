# CodexEngine v5.0 — Advanced Agentic Coding Daemon

CodexEngine is a groundbreaking **Intelligent Model Context Protocol (MCP) Server** and background daemon. Unlike traditional passive memory servers that merely store what an AI tells them to, CodexEngine operates proactively. It runs 24/7 in the background, analyzing local project code, tracking developer behavior, performing deep semantic and security analysis, and providing an AI assistant (like Cursor or Claude) with a highly processed, mathematically backed context of the developer's unique style and the project's state.

---

## 🌟 Vision & Innovation

The core philosophy of CodexEngine is that **AI assistants are powerful but lack persistent, intelligent context.** Every new chat session starts with "amnesia." 
CodexEngine solves this by acting as the **"Hippocampus and Analytical Brain"** for your AI tools. 

### What makes it unique?
1. **Proactive File Watching:** It doesn't wait for prompts. It monitors file changes in real-time.
2. **Bayesian Behavioral Learning:** It builds a statistical profile of your coding habits (e.g., `prefers_async_await`) using Beta distributions, filtering out noise.
3. **Causal Inference (Pearl's Do-Calculus):** It doesn't just find correlations; it understands true causation (e.g., "Using `Thread.Sleep` causes `ProductionTimeout`").
4. **Roslyn AST Deep Analysis:** It performs true syntax tree parsing to catch critical security vulnerabilities (like SQL Injections or hardcoded secrets) before the code is even committed.
5. **Multi-Agent Committee:** Uses simulated localized agents (Security, Performance, Readability) to vote on the quality of the code before recommending it to the LLM.

---

## 🏗️ Architecture Layers

CodexEngine is composed of 12 distinct intelligence layers, running entirely locally with **Zero Cloud Dependencies**. Data is persisted in a local SQLite database.

### 1. The Watcher & Core Engine
- **FileWatcher:** Monitors multiple project roots (e.g., `mcp`, `HR_v.1`, `chat-bot`) simultaneously.
- **EngineLogStream:** Unified logging pipeline that streams real-time data to both a persistent file (`Log/live_stream.log`) and a highly aesthetic WPF GUI.

### 2. Deep Cognitive Learning (The Brain)
- **TendencyStore:** Uses Bayesian learning to accumulate observations about developer behavior. If a developer accepts an async approach multiple times, the AI learns this tendency and biases future recommendations.
- **MarkovBehavior:** Predicts the developer's workflow (e.g., "After editing a Repository, the developer usually edits the Unit Tests").
- **CausalInferenceEngine:** Implements Pearl's Do-Calculus to identify genuine causal relationships in the codebase, preventing the AI from falling for spurious correlations.
- **ThompsonSamplingLearner:** Uses multi-armed bandit strategies to sample the optimal coding strategy (e.g., choosing between an async refactor or a security hardening path) based on historical success rates.

### 3. Security & Semantic Analysis
- **RoslynCodeAnalyzer:** Instead of regex, it uses Microsoft's Roslyn compiler platform to perform deep Abstract Syntax Tree (AST) analysis, instantly flagging issues like `SEC001_HARDCODED_SECRET` and `SEC002_SQL_INJECTION_RISK`.
- **CascadeRefactoringSimulator:** Simulates downstream build impacts of a proposed code change, ensuring that an AI recommendation won't break 50 other files in the project.
- **SymbolicConstraintVerifier:** Ensures invariants are satisfied before code is finalized.

### 4. The Multi-Agent Committee
Before the MCP server sends context to the LLM, a local committee votes on the code's quality:
- **SecurityAgent:** Enforces AST and taint analysis rules.
- **PerformanceAgent:** Checks for blocking threads or suboptimal memory usage.
- **ReadabilityAgent:** Evaluates cyclomatic complexity and modern syntax (like Records/Pattern matching).

---

## 🔌 MCP Integration (How the AI uses it)

CodexEngine exposes its intelligence via the **Model Context Protocol (MCP)**. 

When you ask your AI assistant to write or fix code, the assistant queries CodexEngine behind the scenes:
1. `get_tendency_profile`: AI learns your exact coding style.
2. `reason_over_changes`: AI asks CodexEngine to evaluate multiple candidate fixes using the Multi-Agent Committee.
3. `get_causal_effects`: AI learns what historical architectural choices led to bugs in your specific project.

**The Result:** The AI writes highly personalized, secure, and project-aware code on the very first try, without needing long explanation prompts.

---

## 💻 Tech Stack & Performance
- **Framework:** .NET 8.0 (C#)
- **Persistence:** Local SQLite (`CodexEngine.Persistence`)
- **Code Analysis:** Microsoft.CodeAnalysis (Roslyn)
- **GUI:** Windows Presentation Foundation (WPF) with modern, dynamic, dark-mode styling.
- **Reliability:** 112/112 Unit and Integration tests passing, ensuring mathematically sound cognitive simulations.

---

## 🚀 Getting Started

1. **Launch the Daemon:** Run `CodexEngine.exe` from `bin/Release/net8.0-windows/`.
2. **Configure IDE:** Copy the MCP JSON configuration from the `IDE CONNECTION` tab in the CodexEngine Dashboard.
3. **Paste into Cursor / VS Code:** Add the configuration to your MCP servers list.
4. **Code naturally:** Watch the `Live Terminal Logs` as CodexEngine learns your habits and protects your codebase in real-time.
