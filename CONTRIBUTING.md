# Contributing to Bennu MCP Intelligence Engine

Thank you for contributing to **Bennu**. Follow the guidelines below to set up your local environment, keep the repository clean, and submit verified changes.

---

## Prerequisites

- **OS**: Windows 10 or Windows 11 (x64)
- **SDK**: [.NET 8.0 SDK](https://dotnet.microsoft.com/download/dotnet/8.0)
- **Git**: Git for Windows

---

## Local Development Workflow

```powershell
# 1. Restore and build the full solution (server + tests)
dotnet build CodexEngine.sln -c Debug

# 2. Run the full test suite (unit, property-based & MCP integration tests)
dotnet test CodexEngine.sln -c Debug

# 3. Run Release validation & produce single-file distribution in .\dist\bennu-win-x64
.\publish.ps1
```

### Running the MCP Server Directly

```powershell
dotnet run --project src/CodexEngine/CodexEngine.csproj -- --stdio --project-path .
```

All diagnostic logs are routed to `stderr`; `stdout` strictly carries MCP JSON-RPC frames (`NDJSON` or `Content-Length`, auto-detected per client).

---

## Codebase Layout

| Path | Responsibility |
| :--- | :--- |
| `src/CodexEngine/Core/` | Pipeline orchestration, deterministic hashing, ignore filters, logging, IDE auto-setup |
| `src/CodexEngine/Learning/` | Statistical learning, Bayesian revision, causal Do-Calculus, attention, HDC, GCN, committee |
| `src/CodexEngine/Parser/` | Roslyn analyzer, native Tree-sitter FFI, 53 language adapters, AST/CFG/DFG, LSP client |
| `src/CodexEngine/Persistence/` | SQLite WAL `Database`, bounded channel `WriteBatcher`, `LocalVectorSemanticCache` |
| `src/CodexEngine/Sentinel/` | `DebuggingSentinel` struggle & oscillation monitor |
| `src/CodexEngine/Watcher/` | `FileWatcher`, `GitWatcher`, `GitDiffInspector`, `IntelligentFixer`, `CascadeRefactoringSimulator` |
| `src/CodexEngine/Mcp/` | MCP Tools (`CodexMcpTools`, `CodexMcpSampling`), Resources, Prompts, Stdio Transport, Diagnostics |
| `tests/CodexEngine.Tests/` | xUnit & FsCheck property-based verification suite |
| `lib/` | Prebuilt Windows x64 `tree-sitter.dll` and per-language grammar DLLs |

---

## Pull Request Guidelines

1. **Keep Root Clean**: Do not commit build outputs (`bin/`, `obj/`, `dist/`, `publish_out/`), local `.db` files, or generated reports (`reports/`). Auditor outputs belong under `reports/` (gitignored).
2. **Thread-Safety & Determinism**: Avoid `string.GetHashCode()` for persistent keys, buckets, or seeds; use [`DeterministicHash`](src/CodexEngine/Core/DeterministicHash.cs).
3. **MCP Tool Contracts**: Every `[McpServerTool]` method parameter (except `CancellationToken` / injected framework types) must carry `[Description("...")]`, and any tool accessing local file paths must validate paths via `EnsureWithinProjectRoot`.
4. **Verify Before Opening a PR**: Ensure `dotnet test CodexEngine.sln` passes with zero failures and zero new warnings.
