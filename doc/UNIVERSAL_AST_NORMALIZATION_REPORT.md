# Universal AST Normalization Report
**Generated**: 2026-07-27 16:22:18 UTC

This report verifies the structural mapping of native Tree-sitter AST nodes to CodexEngine's grammar-independent `UniversalNodeKind` schema.

## Normalization Status Matrix
| Language | Native Root Type | Universal Root Kind | Mapped Nodes | Unknown Nodes Mapped? | Status |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `bash` | N/A (Fallback Used) | N/A | No | No | - |
| `c` | N/A (Fallback Used) | N/A | No | No | - |
| `clojure` | N/A (Fallback Used) | N/A | No | No | - |
| `cmake` | N/A (Fallback Used) | N/A | No | No | - |
| `cpp` | N/A (Fallback Used) | N/A | No | No | - |
| `csharp` | N/A (Fallback Used) | N/A | No | No | - |
| `css` | N/A (Fallback Used) | N/A | No | No | - |
| `dart` | N/A (Fallback Used) | N/A | No | No | - |
| `dockerfile` | N/A (Fallback Used) | N/A | No | No | - |
| `elixir` | N/A (Fallback Used) | N/A | No | No | - |
| `elm` | N/A (Fallback Used) | N/A | No | No | - |
| `erlang` | N/A (Fallback Used) | N/A | No | No | - |
| `fortran` | N/A (Fallback Used) | N/A | No | No | - |
| `fsharp` | N/A (Fallback Used) | N/A | No | No | - |
| `glsl` | N/A (Fallback Used) | N/A | No | No | - |
| `go` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `graphql` | N/A (Fallback Used) | N/A | No | No | - |
| `groovy` | N/A (Fallback Used) | N/A | No | No | - |
| `haskell` | N/A (Fallback Used) | N/A | No | No | - |
| `html` | N/A (Fallback Used) | N/A | No | No | - |
| `java` | N/A (Fallback Used) | N/A | No | No | - |
| `javascript` | N/A (Fallback Used) | N/A | No | No | - |
| `json` | N/A (Fallback Used) | N/A | No | No | - |
| `julia` | N/A (Fallback Used) | N/A | No | No | - |
| `kotlin` | N/A (Fallback Used) | N/A | No | No | - |
| `latex` | N/A (Fallback Used) | N/A | No | No | - |
| `lisp` | N/A (Fallback Used) | N/A | No | No | - |
| `lua` | N/A (Fallback Used) | N/A | No | No | - |
| `markdown` | N/A (Fallback Used) | N/A | No | No | - |
| `nix` | N/A (Fallback Used) | N/A | No | No | - |
| `objc` | N/A (Fallback Used) | N/A | No | No | - |
| `ocaml` | N/A (Fallback Used) | N/A | No | No | - |
| `pascal` | N/A (Fallback Used) | N/A | No | No | - |
| `perl` | N/A (Fallback Used) | N/A | No | No | - |
| `php` | N/A (Fallback Used) | N/A | No | No | - |
| `powershell` | N/A (Fallback Used) | N/A | No | No | - |
| `protobuf` | N/A (Fallback Used) | N/A | No | No | - |
| `python` | N/A (Fallback Used) | N/A | No | No | - |
| `r` | N/A (Fallback Used) | N/A | No | No | - |
| `ruby` | N/A (Fallback Used) | N/A | No | No | - |
| `rust` | N/A (Fallback Used) | N/A | No | No | - |
| `scala` | N/A (Fallback Used) | N/A | No | No | - |
| `solidity` | N/A (Fallback Used) | N/A | No | No | - |
| `sql` | N/A (Fallback Used) | N/A | No | No | - |
| `swift` | N/A (Fallback Used) | N/A | No | No | - |
| `toml` | N/A (Fallback Used) | N/A | No | No | - |
| `typescript` | N/A (Fallback Used) | N/A | No | No | - |
| `verilog` | N/A (Fallback Used) | N/A | No | No | - |
| `vhdl` | N/A (Fallback Used) | N/A | No | No | - |
| `vim` | N/A (Fallback Used) | N/A | No | No | - |
| `wgsl` | N/A (Fallback Used) | N/A | No | No | - |
| `yaml` | N/A (Fallback Used) | N/A | No | No | - |
| `zig` | N/A (Fallback Used) | N/A | No | No | - |
