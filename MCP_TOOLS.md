# Bennu MCP Tools

## Analysis
| Tool | Description |
|------|-------------|
| `analyze_file_deep` | Full 12-layer analysis: AST, DataFlow, Anomalies, Constraints, Bayesian, MAML, Intent |
| `summarize` | 5-10 line concise summary (callEdges, findings, symbols, confidence) |
| `analyze_diff` | Compare old vs new code, detect new/fixed findings, confidence delta |

## Fixes
| Tool | Description |
|------|-------------|
| `apply_fix` | AST-aware fix via IntelligentFixer (C#, JS/TS, Python, Swift) |
| `fixer_capabilities` | List supported tendencies per language |

## Memory & Patterns
| Tool | Description |
|------|-------------|
| `get_tendency_profile` | Developer tendency profile (confidence ≥ 20) |
| `recall` / `remember` | Statistical memory read/write |
| `predict_next_file` | Markov-based file prediction |
| `mine_workflow_patterns` | GSP sequential workflow mining |
| `get_episodic_memory` | Long-term session recall |
| `get_causal_effects` | Pearl Do-Calculus P(Effect \| do(Cause)) |

## Code Analysis
| Tool | Description |
|------|-------------|
| `trace_cross_language_boundary` | Cross-language dependency graphs |
| `analyze_multi_file_semantics` | Multi-file import/reference traces |
| `simulate_refactoring_cascade` | Impact prediction across dependents |
| `inspect_git_changes` | Git diff vs tendency alignment |
| `reason_over_code_changes` | Hopfield/Softmax candidate evaluation |
| `committee_vote` | Multi-agent weighted voting |
| `get_gcn_importance` | Graph Convolutional Network importance ranking |

## Audits
| Tool | Description |
|------|-------------|
| `run_deep_semantic_audit` | Multi-language adversarial semantic audit |
| `run_backend_reality_audit` | Language backend qualification matrix |
| `run_language_reality_audit` | Grammar capability & runtime metrics |
| `run_treesitter_library_reality_audit` | Native binding reality audit |
| `verify_mcp_result` | Output contract verification |
| `verify_code_mcp_connection` | Code-to-MCP execution chain verification |
| `correlate_runtime_execution` | Static vs runtime evidence correlation |

## Project
| Tool | Description |
|------|-------------|
| `get_project_briefing` | Session snapshot, tendencies, struggles |
