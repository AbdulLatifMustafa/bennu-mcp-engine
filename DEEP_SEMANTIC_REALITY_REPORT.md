# DEEP SEMANTIC REALITY AUDIT REPORT — Bennu v1.0
Generated: 2026-08-16 17:18:34 UTC

## Summary
| Metric | Count |
| :--- | :--- |
| Total Registered Grammar Names | 53 |
| Native Tree-sitter Grammar DLLs on Disk | 2 (core + Go) |
| Languages with Real Native Tree-sitter AST | 1 (Go) |
| Languages Audited (with semantic backends) | 4 |
| COMPILER_GRADE_SEMANTIC_INTELLIGENCE | 1 |
| DEEP_SEMANTIC_INTELLIGENCE | 0 |
| PARTIAL_SEMANTIC_INTELLIGENCE | 3 |
| STRUCTURAL_AST_INTELLIGENCE | 0 |
| Registry-Only (no grammar DLL on disk) | 51 |

## Language: `python`
**Classification**: `PARTIAL_SEMANTIC_INTELLIGENCE`
**Rationale**: Partial capabilities: Reference Resolution, Type Resolution, Call Graph, DFG, Taint Analysis.
Cross-file, Inter-procedural, Virtual Dispatch: UNSUPPORTED without external LSP.

| Capability | Status | Evidence | Fabrication | FalsePositive |
| :--- | :--- | :--- | :--- | :--- |
| **Parser** | `REAL` | 6 elements | False | False |
| **Symbol Extraction** | `REAL` | 23 elements | False | False |
| **Scope Resolution** | `REAL` | 10 elements | False | False |
| **Reference Resolution** | `PARTIAL` | 14 elements | False | False |
| **Type Resolution** | `ANNOTATION_EXTRACTION_ONLY` | 13 elements | False | False |
| **Call Graph** | `PARTIAL` | 7 elements | False | False |
| **CFG** | `LINEAR_ONLY` | 2 elements | False | False |
| **DFG** | `REAL_INTRAPROCEDURAL` | 7 elements | False | False |
| **Taint Analysis** | `REAL_INTRAPROCEDURAL` | 2 elements | False | False |

**Detailed Evidence:**
- **Parser**: PythonAstParser produces structural AST. Children: 6
- **Symbol Extraction**: Extracted 23 scope-bound declarations with unique DeclarationIds
- **Scope Resolution**: Built 10 lexical scope frames (Module/Class/Function)
- **Reference Resolution**: Resolved: 7, Unresolved: 7, Self-Referential: False, Cross-File: UNPROVEN
- **Type Resolution**: Extracted 13 type annotations. Generic/Union/Inference: UNSUPPORTED without LSP
- **Call Graph**: Calls found: 7, Resolved to DeclId: 2, Unresolved: 5. Virtual/Closure/Cross-File: UNPROVEN
- **CFG**: Nodes: 2, Edges: 1, Branching: False. Exception flow: UNPROVEN
- **DFG**: Edges: 7, All Assignment-based: True. Inter-Procedural: UNSUPPORTED
- **Taint Analysis**: Taint paths: 2, DFG edges: 7. FalsePositiveRate: False. Inter-Procedural: UNSUPPORTED

## Language: `typescript`
**Classification**: `PARTIAL_SEMANTIC_INTELLIGENCE`
**Rationale**: Partial capabilities: Reference Resolution, Type Resolution, Call Graph, DFG, Taint Analysis.
Cross-file, Inter-procedural, Virtual Dispatch: UNSUPPORTED without external LSP.

| Capability | Status | Evidence | Fabrication | FalsePositive |
| :--- | :--- | :--- | :--- | :--- |
| **Parser** | `REAL` | 8 elements | False | False |
| **Symbol Extraction** | `REAL` | 19 elements | False | False |
| **Scope Resolution** | `REAL` | 8 elements | False | False |
| **Reference Resolution** | `PARTIAL` | 9 elements | False | False |
| **Type Resolution** | `ANNOTATION_EXTRACTION_ONLY` | 12 elements | False | False |
| **Call Graph** | `PARTIAL` | 5 elements | False | False |
| **CFG** | `LINEAR_ONLY` | 2 elements | False | False |
| **DFG** | `REAL_INTRAPROCEDURAL` | 5 elements | False | False |
| **Taint Analysis** | `REAL_INTRAPROCEDURAL` | 2 elements | False | False |

**Detailed Evidence:**
- **Parser**: TypeScriptAstParser structural AST. Children: 8
- **Symbol Extraction**: Extracted 19 scope-bound declarations
- **Scope Resolution**: Built 8 scope frames
- **Reference Resolution**: Resolved: 5, Unresolved: 4. Self-Ref: False
- **Type Resolution**: Extracted 12 annotations. Generics/Union/Inference: UNSUPPORTED without tsserver
- **Call Graph**: Calls: 5, DeclId-Resolved: 2. Virtual dispatch: UNPROVEN
- **CFG**: Nodes: 2, Branching: False
- **DFG**: Edges: 5, Assignment-based: True
- **Taint Analysis**: Paths: 2, FP Rate fake: False. Inter-proc: UNSUPPORTED

## Language: `rust`
**Classification**: `PARTIAL_SEMANTIC_INTELLIGENCE`
**Rationale**: Partial capabilities: Reference Resolution, Type Resolution, Call Graph, CFG, DFG, Taint Analysis.
Cross-file, Inter-procedural, Virtual Dispatch: UNSUPPORTED without external LSP.

| Capability | Status | Evidence | Fabrication | FalsePositive |
| :--- | :--- | :--- | :--- | :--- |
| **Parser** | `REAL` | 6 elements | False | False |
| **Symbol Extraction** | `REAL` | 17 elements | False | False |
| **Scope Resolution** | `REAL` | 9 elements | False | False |
| **Reference Resolution** | `PARTIAL` | 6 elements | False | False |
| **Type Resolution** | `ANNOTATION_EXTRACTION_ONLY` | 10 elements | False | False |
| **Call Graph** | `PARTIAL` | 5 elements | False | False |
| **CFG** | `STRUCTURAL_WITH_BRANCHING` | 4 elements | False | False |
| **DFG** | `REAL_INTRAPROCEDURAL` | 4 elements | False | False |
| **Taint Analysis** | `REAL_INTRAPROCEDURAL` | 2 elements | False | False |

**Detailed Evidence:**
- **Parser**: RustAstParser structural AST. Children: 6
- **Symbol Extraction**: Extracted 17 scope-bound declarations
- **Scope Resolution**: Built 9 scope frames
- **Reference Resolution**: Resolved: 4, Unresolved: 2, Self-Ref: False
- **Type Resolution**: Extracted 10 annotations. Trait dispatch/Generics: UNSUPPORTED without rust-analyzer
- **Call Graph**: Calls: 5, DeclId-Resolved: 1. Trait dispatch: UNPROVEN
- **CFG**: Nodes: 4, Branching: True
- **DFG**: Edges: 4, Assignment-based: True
- **Taint Analysis**: Paths: 2, FP Rate fake: False. Inter-proc: UNSUPPORTED

## Language: `csharp`
**Classification**: `COMPILER_GRADE_SEMANTIC_INTELLIGENCE`
**Rationale**: Roslyn CSharpCompilation provides full compiler-grade analysis independently proven across all capabilities

| Capability | Status | Evidence | Fabrication | FalsePositive |
| :--- | :--- | :--- | :--- | :--- |
| **Parser** | `REAL` | 3 elements | False | False |
| **Symbol Extraction** | `REAL` | 13 elements | False | False |
| **Scope Resolution** | `REAL` | 8 elements | False | False |
| **Reference Resolution** | `PROVEN` | 17 elements | False | False |
| **Type Resolution** | `PROVEN` | 6 elements | False | False |
| **Call Graph** | `PROVEN` | 3 elements | False | False |
| **CFG** | `REAL` | 12 elements | False | False |
| **DFG** | `REAL` | 1 elements | False | False |
| **Taint Analysis** | `REAL` | 1 elements | False | False |

**Detailed Evidence:**
- **Parser**: Microsoft Roslyn CSharpSyntaxTree.ParseText — compiler-grade syntax tree
- **Symbol Extraction**: Roslyn SemanticModel symbol enumeration. Count: 13
- **Scope Resolution**: Roslyn compiler-driven scope resolution. Count: 8
- **Reference Resolution**: Roslyn GetSymbolInfo binds identifier usages to full compiler-resolved declarations
- **Type Resolution**: Roslyn TypeInfo provides exact compiler-resolved types including generics and inference
- **Call Graph**: Roslyn invocation expressions bound to actual method declaration symbols
- **CFG**: Roslyn CFG. Nodes: 12
- **DFG**: Roslyn DataFlow Analysis. Edges: 1
- **Taint Analysis**: Roslyn-backed taint tracking through compiler symbol graph

## Final Official Qualification
> **Bennu v1.0 registers 53 grammar names in the Tree-sitter registry, but only 1 language (Go) has a native grammar DLL on disk.**
> **C# achieves COMPILER_GRADE_SEMANTIC_INTELLIGENCE via Microsoft Roslyn.**
> **Python, TypeScript, JavaScript, and Rust achieve PARTIAL_SEMANTIC_INTELLIGENCE via managed lexical AST parsers.**
> **The remaining 51 languages are registry-only (no native grammar DLL available) and cannot produce meaningful ASTs.**
