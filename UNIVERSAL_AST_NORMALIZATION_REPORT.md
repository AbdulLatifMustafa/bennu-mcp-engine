# Universal AST Normalization Report
**Generated**: 2026-12-12 19:06:38 UTC

This report verifies the structural mapping of native Tree-sitter AST nodes to CodexEngine's grammar-independent `UniversalNodeKind` schema.

## Normalization Status Matrix
| Language | Native Root Type | Universal Root Kind | Mapped Nodes | Unknown Nodes Mapped? | Status |
| :--- | :--- | :--- | :---: | :---: | :--- |
| `bash` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `c` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `clojure` | `source` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `cmake` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `cpp` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `csharp` | `compilation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `css` | `stylesheet` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `dart` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `dockerfile` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `elixir` | `source` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `elm` | `file` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `erlang` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `fortran` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `fsharp` | `file` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `glsl` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `go` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `graphql` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `groovy` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `haskell` | `haskell` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `html` | `document` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `java` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `javascript` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `json` | `document` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `julia` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `kotlin` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `latex` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `lisp` | `source` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `lua` | `chunk` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `markdown` | `document` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `nix` | `source_code` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `objc` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `ocaml` | `compilation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `pascal` | `root` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `perl` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `php` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `powershell` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `protobuf` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `python` | `module` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `r` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `ruby` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `rust` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `scala` | `compilation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `solidity` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `sql` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `swift` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `toml` | `document` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `typescript` | `program` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `verilog` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `vhdl` | `design_file` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `vim` | `script_file` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `wgsl` | `translation_unit` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `yaml` | `stream` | `Program` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
| `zig` | `source_file` | `SourceFile` | Yes | Yes (UniversalNodeKind.Unknown) | ✅ VERIFIED |
