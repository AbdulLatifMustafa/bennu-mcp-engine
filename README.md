# Bennu MCP Intelligence Engine

[![Build & Test](https://github.com/AbdulLatifMustafa/bennu-mcp-engine/actions/workflows/ci.yml/badge.svg)](https://github.com/AbdulLatifMustafa/bennu-mcp-engine/actions/workflows/ci.yml)
[![.NET 8](https://img.shields.io/badge/.NET-8.0%20Windows-512BD4)](https://dotnet.microsoft.com/)
[![MCP](https://img.shields.io/badge/MCP-Stdio%20(NDJSON%20%7C%20Content--Length)-10B981)](https://modelcontextprotocol.io/)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](LICENSE)

**Bennu** is a local, zero-cloud Model Context Protocol (MCP) server and code-intelligence engine built in C# (.NET 8) for Windows AI coding environments (Google Antigravity, Cursor, Claude Desktop, VS Code, Windsurf, Roo Code, Cline, Zed, Continue.dev, and JetBrains).

Instead of burning LLM context tokens on repeated raw-file reads, Bennu performs deterministic AST parsing, Roslyn compiler diagnostics, data-flow taint analysis, multi-agent code review, and persistent developer-style learning locally in SQLite (WAL mode).

---

## Key Capabilities

- **Polyglot AST & Compiler Intelligence**:
  - Compiler-grade C# semantic and security analysis via **Microsoft Roslyn**.
  - **53 registered Tree-sitter grammars** backed by native `tree-sitter-*.dll` libraries (`lib/`) and structured managed fallbacks, plus optional persistent LSP enrichment (`PolyglotLspAnalyzer`).
- **18-Layer Analytical & Cognitive Pipeline**:
  - Data-flow taint tracking (`DataFlowAnalyzer`), Bayesian developer belief revision, Pearl Do-Calculus causal inference, Thompson Sampling, self-attention context scoring, Welford + Bayesian-shrinkage anomaly detection, Kneser-Ney token prediction, 2-layer symmetric normalized GCN code graphs, and multi-agent committee voting.
- **Token Optimization (`detailLevel` & `summarize`)**:
  - `analyze_file_deep` supports `detailLevel: "compact" | "standard" | "full"` (up to >85% payload reduction in `compact` mode).
  - `summarize` returns concise 5–10 line file summaries (`symbols`, `callEdges`, findings, risk score, confidence).
- **Adaptive Dual-Mode MCP Transport (`--stdio`)**:
  - Auto-detects client framing on the wire and responds cleanly in either **NDJSON** (standard MCP clients) or **`Content-Length` headers** (LSP-framed hosts).
  - Exposes **34 MCP tools**, **9 live MCP resources**, and **3 structured prompts** with strict project-root path-traversal protection (`EnsureWithinProjectRoot`).
- **One-Command IDE Auto-Configuration**:
  - Injects Bennu into installed IDE configs automatically via `--setup-all` or editor-specific flags.
- **Monorepo Memory Safeguards & SQLite WAL Persistence**:
  - `IgnoreFilter` skips `bin/`, `obj/`, `node_modules/`, `.git/`, `dist/`, etc., on project-relative segments, while `ProjectSymbolIndex` enforces a `50,000`-symbol ceiling and `WriteBatcher` batches SQLite writes off the hot path.

---

## Quick Start

### 1. Build from Source (Windows x64)

**Requirements:**
- Windows 10 / 11 (x64)
- [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)

```powershell
# Clone repository
git clone https://github.com/AbdulLatifMustafa/bennu-mcp-engine.git
cd bennu-mcp-engine

# Build and run the full test suite (346 tests)
dotnet test CodexEngine.sln -c Debug
```

### 2. Publish a Local Distribution

Run the release packaging script to build a single-file binary and bundle the 54 native Tree-sitter DLLs under `lib/`:

```powershell
# Default output: .\dist\bennu-win-x64
powershell -ExecutionPolicy Bypass -File .\publish.ps1

# Optional custom output path or self-contained runtime bundle
powershell -ExecutionPolicy Bypass -File .\publish.ps1 -TargetDeployDir "D:\Tools\Bennu" -SelfContained
```

### 3. Configure Your IDE (`1-Click Setup`)

```powershell
# Configure all supported IDEs automatically
.\dist\bennu-win-x64\Bennu.exe --setup-all

# Or target a specific IDE
.\dist\bennu-win-x64\Bennu.exe --setup-antigravity
.\dist\bennu-win-x64\Bennu.exe --setup-cursor
.\dist\bennu-win-x64\Bennu.exe --setup-claude
.\dist\bennu-win-x64\Bennu.exe --setup-vscode
.\dist\bennu-win-x64\Bennu.exe --setup-windsurf
.\dist\bennu-win-x64\Bennu.exe --setup-roo
.\dist\bennu-win-x64\Bennu.exe --setup-zed
.\dist\bennu-win-x64\Bennu.exe --setup-continue
.\dist\bennu-win-x64\Bennu.exe --setup-jetbrains
```

#### Manual MCP Configuration Example

```json
{
  "mcpServers": {
    "bennu": {
      "command": "D:\\Tools\\Bennu\\Bennu.exe",
      "args": ["--stdio", "--project-path", "${workspaceFolder}"]
    }
  }
}
```

### CLI Modes

| Flag | Behavior |
| :--- | :--- |
| `--stdio [--project-path <dir>]` | Starts headless MCP server over stdin/stdout (logs redirected to stderr). |
| `--gui` | Launches the WPF desktop monitoring dashboard alongside the background host. |
| `--setup-all` / `--setup-<ide>` | Automatically registers Bennu in local IDE MCP configs. |
| `--install` / `--uninstall` | Installs or removes Bennu as a Windows Service (`sc.exe`). |
| `--stat` / `--snapshot [path]` | Prints in-memory statistics or exports a JSON state snapshot. |

---

## Repository Structure

```text
.
├── .github/workflows/ci.yml      # GitHub Actions Windows build, test & artifact pipeline
├── src/CodexEngine/              # Core MCP server, 18-layer pipeline, parsers & WPF dashboard
├── tests/CodexEngine.Tests/      # Unit, property-based (FsCheck), integration & MCP stdio tests
├── doc/                          # Architecture guide, MCP API reference, grammar build script
├── lib/                          # Precompiled Windows x64 Tree-sitter runtime & 53 grammar DLLs
├── grammar_sources/              # Upstream Tree-sitter grammar C sources
├── local_libs/                   # Local native support libraries
├── native_sources/               # Native binding build helpers
├── CodexEngine.sln               # Root Visual Studio / dotnet solution (src + tests)
├── publish.ps1                   # Portable Release bundler (single-file EXE + lib/)
├── CHANGELOG.md                  # Detailed version release history
├── CONTRIBUTING.md               # Developer setup & contribution guidelines
└── LICENSE                       # MIT License
```

---

## Documentation

- [**Architecture & Pipeline Deep Dive**](doc/ARCHITECTURE.md) — 18-layer execution flow, statistical algorithms, caching, and persistence.
- [**MCP Tools, Resources & Prompts Reference**](doc/MCP_TOOLS.md) — Full specification of all **34** tools, **9** resource URIs, and **3** prompts.
- [**Changelog**](CHANGELOG.md) — Detailed technical notes for `v1.1.0` and `v1.0.0`.
- [**Contributing Guide**](CONTRIBUTING.md) — Local development workflow, testing standards, and PR checklist.

---

## Support and Sponsorship

Contributions and sponsorships to support ongoing maintenance can be directed to:

| Channel / Gateway | Address / ID | Network |
| :--- | :--- | :--- |
| **USDT** | `TTRtrJg18D6uDjZvb1SsmmQLiP2LzzB37u` | TRC20 (TRON) |
| **Binance Pay ID** | `457882565` | Binance |

---

## License

Licensed under the [MIT License](LICENSE).
