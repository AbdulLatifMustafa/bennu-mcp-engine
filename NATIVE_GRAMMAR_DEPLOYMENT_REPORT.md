# Native Grammar Deployment & ABI Validation Report
**Generated**: 2026-12-12 19:06:38 UTC | **OS**: Microsoft Windows 10.0.19045 | **Process Arch**: X64

## Deployment Status Counts
| Status | Count |
| :--- | :--- |
| `NATIVE_AST_VERIFIED` | **53** |
| `ASSET_FOUND` (Unverified) | 0 |
| `NOT_INSTALLED` | 0 |
| `LOAD_FAILED` | 0 |
| `SYMBOL_MISSING` | 0 |
| `ABI_INCOMPATIBLE` | 0 |
| `PARSER_CREATION_FAILED` | 0 |
| `PARSE_FAILED` | 0 |

## Active Grammar Evidence Matrix
| Language | Path | SHA-256 | Arch | Symbol | Parser Created? | Parse Succeeded? | AST Root | Child Count | Max Depth |
| :--- | :--- | :--- | :---: | :---: | :---: | :---: | :--- | :---: | :---: |
| `bash` | `tree-sitter-bash.dll` | `c24819fa16...` | X64 | `tree_sitter_bash` | True | True | `program` | 3 | 3 |
| `c` | `tree-sitter-c.dll` | `5a4382805d...` | X64 | `tree_sitter_c` | True | True | `translation_unit` | 5 | 11 |
| `clojure` | `tree-sitter-clojure.dll` | `149a7d6dfc...` | X64 | `tree_sitter_clojure` | True | True | `source` | 10 | 2 |
| `cmake` | `tree-sitter-cmake.dll` | `3fb543b0fc...` | X64 | `tree_sitter_cmake` | True | True | `source_file` | 3 | 2 |
| `cpp` | `tree-sitter-cpp.dll` | `3611faa03f...` | X64 | `tree_sitter_cpp` | True | True | `translation_unit` | 7 | 11 |
| `csharp` | `tree-sitter-csharp.dll` | `c906f34eba...` | X64 | `tree_sitter_c_sharp` | True | True | `compilation_unit` | 2 | 4 |
| `css` | `tree-sitter-css.dll` | `04514f328b...` | X64 | `tree_sitter_css` | True | True | `stylesheet` | 2 | 4 |
| `dart` | `tree-sitter-dart.dll` | `7187750a05...` | X64 | `tree_sitter_dart` | True | True | `program` | 2 | 14 |
| `dockerfile` | `tree-sitter-dockerfile.dll` | `fc4f232fd5...` | X64 | `tree_sitter_dockerfile` | True | True | `source_file` | 1 | 2 |
| `elixir` | `tree-sitter-elixir.dll` | `8ab8f397df...` | X64 | `tree_sitter_elixir` | True | True | `source` | 3 | 7 |
| `elm` | `tree-sitter-elm.dll` | `2bec45b555...` | X64 | `tree_sitter_elm` | True | True | `file` | 1 | 3 |
| `erlang` | `tree-sitter-erlang.dll` | `ab227eecda...` | X64 | `tree_sitter_erlang` | True | True | `source_file` | 8 | 3 |
| `fortran` | `tree-sitter-fortran.dll` | `41996db779...` | X64 | `tree_sitter_fortran` | True | True | `translation_unit` | 1 | 2 |
| `fsharp` | `tree-sitter-fsharp.dll` | `d1e394eebc...` | X64 | `tree_sitter_fsharp` | True | True | `file` | 3 | 4 |
| `glsl` | `tree-sitter-glsl.dll` | `c5996a69dc...` | X64 | `tree_sitter_glsl` | True | True | `translation_unit` | 2 | 4 |
| `go` | `tree-sitter-go.dll` | `0e7658a725...` | X64 | `tree_sitter_go` | True | True | `source_file` | 7 | 13 |
| `graphql` | `tree-sitter-graphql.dll` | `3c20dcf462...` | X64 | `tree_sitter_graphql` | True | True | `source_file` | 2 | 8 |
| `groovy` | `tree-sitter-groovy.dll` | `3140042b5b...` | X64 | `tree_sitter_groovy` | True | True | `source_file` | 2 | 3 |
| `haskell` | `tree-sitter-haskell.dll` | `fa7826958b...` | X64 | `tree_sitter_haskell` | True | True | `haskell` | 2 | 6 |
| `html` | `tree-sitter-html.dll` | `e0299add73...` | X64 | `tree_sitter_html` | True | True | `document` | 1 | 1 |
| `java` | `tree-sitter-java.dll` | `1d6ad17a32...` | X64 | `tree_sitter_java` | True | True | `program` | 2 | 12 |
| `javascript` | `tree-sitter-javascript.dll` | `1677e60846...` | X64 | `tree_sitter_javascript` | True | True | `program` | 2 | 6 |
| `json` | `tree-sitter-json.dll` | `7e9fb14bba...` | X64 | `tree_sitter_json` | True | True | `document` | 3 | 2 |
| `julia` | `tree-sitter-julia.dll` | `35f7cd8d92...` | X64 | `tree_sitter_julia` | True | True | `source_file` | 2 | 5 |
| `kotlin` | `tree-sitter-kotlin.dll` | `a9cc6e17b0...` | X64 | `tree_sitter_kotlin` | True | True | `source_file` | 2 | 13 |
| `latex` | `tree-sitter-latex.dll` | `ed2c2367c7...` | X64 | `tree_sitter_latex` | True | True | `source_file` | 4 | 3 |
| `lisp` | `tree-sitter-lisp.dll` | `cf1a775b74...` | X64 | `tree_sitter_commonlisp` | True | True | `source` | 9 | 2 |
| `lua` | `tree-sitter-lua.dll` | `192d6e7d42...` | X64 | `tree_sitter_lua` | True | True | `chunk` | 3 | 9 |
| `markdown` | `tree-sitter-markdown.dll` | `05f1c47646...` | X64 | `tree_sitter_markdown` | True | True | `document` | 1 | 4 |
| `nix` | `tree-sitter-nix.dll` | `e6146e4631...` | X64 | `tree_sitter_nix` | True | True | `source_code` | 2 | 9 |
| `objc` | `tree-sitter-objc.dll` | `2cabc3cd1d...` | X64 | `tree_sitter_objc` | True | True | `translation_unit` | 2 | 4 |
| `ocaml` | `tree-sitter-ocaml.dll` | `d20400064d...` | X64 | `tree_sitter_ocaml` | True | True | `compilation_unit` | 2 | 6 |
| `pascal` | `tree-sitter-pascal.dll` | `df2c632e72...` | X64 | `tree_sitter_pascal` | True | True | `root` | 3 | 2 |
| `perl` | `tree-sitter-perl.dll` | `b0604d5d25...` | X64 | `tree_sitter_perl` | True | True | `source_file` | 2 | 9 |
| `php` | `tree-sitter-php.dll` | `72a0985420...` | X64 | `tree_sitter_php` | True | True | `program` | 3 | 11 |
| `powershell` | `tree-sitter-powershell.dll` | `2bc9fbd509...` | X64 | `tree_sitter_powershell` | True | True | `ERROR` | 5 | 2 |
| `protobuf` | `tree-sitter-protobuf.dll` | `9f1e1b598e...` | X64 | `tree_sitter_proto` | True | True | `source_file` | 2 | 2 |
| `python` | `tree-sitter-python.dll` | `833027d47b...` | X64 | `tree_sitter_python` | True | True | `module` | 2 | 4 |
| `r` | `tree-sitter-r.dll` | `8dda7354d4...` | X64 | `tree_sitter_r` | True | True | `program` | 8 | 3 |
| `ruby` | `tree-sitter-ruby.dll` | `589e9c2f94...` | X64 | `tree_sitter_ruby` | True | True | `program` | 2 | 12 |
| `rust` | `tree-sitter-rust.dll` | `cd9aba4067...` | X64 | `tree_sitter_rust` | True | True | `source_file` | 3 | 4 |
| `scala` | `tree-sitter-scala.dll` | `ae314d9d5a...` | X64 | `tree_sitter_scala` | True | True | `compilation_unit` | 2 | 4 |
| `solidity` | `tree-sitter-solidity.dll` | `4f760eaad7...` | X64 | `tree_sitter_solidity` | True | True | `source_file` | 2 | 4 |
| `sql` | `tree-sitter-sql.dll` | `4911cc7530...` | X64 | `tree_sitter_sql` | True | True | `program` | 1 | 2 |
| `swift` | `tree-sitter-swift.dll` | `c0fb9ddf97...` | X64 | `tree_sitter_swift` | True | True | `program` | 3 | 6 |
| `toml` | `tree-sitter-toml.dll` | `7580d9618a...` | X64 | `tree_sitter_toml` | True | True | `ERROR` | 6 | 2 |
| `typescript` | `tree-sitter-typescript.dll` | `1794306cfb...` | X64 | `tree_sitter_typescript` | True | True | `program` | 2 | 6 |
| `verilog` | `tree-sitter-verilog.dll` | `b625223191...` | X64 | `tree_sitter_verilog` | True | True | `source_file` | 2 | 2 |
| `vhdl` | `tree-sitter-vhdl.dll` | `dc6e28cd6b...` | X64 | `tree_sitter_vhdl` | True | True | `ERROR` | 3 | 3 |
| `vim` | `tree-sitter-vim.dll` | `931214ae37...` | X64 | `tree_sitter_vim` | True | True | `script_file` | 2 | 3 |
| `wgsl` | `tree-sitter-wgsl.dll` | `433a1a94b5...` | X64 | `tree_sitter_wgsl` | True | True | `translation_unit` | 2 | 2 |
| `yaml` | `tree-sitter-yaml.dll` | `8761cfb64e...` | X64 | `tree_sitter_yaml` | True | True | `stream` | 1 | 4 |
| `zig` | `tree-sitter-zig.dll` | `de8bc4c81e...` | X64 | `tree_sitter_zig` | True | True | `source_file` | 2 | 6 |
