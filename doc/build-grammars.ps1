$tmp = "$env:TEMP\ts_build"
$outDir = "C:\Users\BodyBoy\Desktop\Bennu"
New-Item -ItemType Directory -Path $tmp -Force | Out-Null

$grammars = @(
    @{id="csharp";     org="tree-sitter";             repo="tree-sitter-c-sharp";      branch="master"},
    @{id="python";     org="tree-sitter";             repo="tree-sitter-python";      branch="master"},
    @{id="typescript"; org="tree-sitter";             repo="tree-sitter-typescript";  branch="master"; subdir="typescript"},
    @{id="javascript"; org="tree-sitter";             repo="tree-sitter-javascript";  branch="master"},
    @{id="rust";       org="tree-sitter";             repo="tree-sitter-rust";        branch="master"},
    @{id="java";       org="tree-sitter";             repo="tree-sitter-java";        branch="master"},
    @{id="cpp";        org="tree-sitter";             repo="tree-sitter-cpp";         branch="master"},
    @{id="c";          org="tree-sitter";             repo="tree-sitter-c";           branch="master"},
    @{id="php";        org="tree-sitter";             repo="tree-sitter-php";         branch="master"},
    @{id="ruby";       org="tree-sitter";             repo="tree-sitter-ruby";        branch="master"},
    @{id="swift";      org="tree-sitter";             repo="tree-sitter-swift";       branch="master"},
    @{id="kotlin";     org="tree-sitter-grammars";    repo="tree-sitter-kotlin";      branch="master"},
    @{id="dart";       org="UserNobody14";            repo="tree-sitter-dart";        branch="master"},
    @{id="lua";        org="tree-sitter-grammars";    repo="tree-sitter-lua";         branch="master"},
    @{id="bash";       org="tree-sitter";             repo="tree-sitter-bash";        branch="master"},
    @{id="haskell";    org="tree-sitter";             repo="tree-sitter-haskell";     branch="master"},
    @{id="elixir";     org="elixir-lang";             repo="tree-sitter-elixir";      branch="main"},
    @{id="erlang";     org="WhatsApp";                repo="tree-sitter-erlang";      branch="master"},
    @{id="scala";      org="tree-sitter";             repo="tree-sitter-scala";       branch="master"},
    @{id="julia";      org="tree-sitter";             repo="tree-sitter-julia";       branch="master"},
    @{id="r";          org="r-lib";                   repo="tree-sitter-r";           branch="main"},
    @{id="zig";        org="tree-sitter-grammars";    repo="tree-sitter-zig";         branch="master"},
    @{id="solidity";   org="JoranHonig";              repo="tree-sitter-solidity";    branch="master"},
    @{id="sql";        org="DerekStride";             repo="tree-sitter-sql";         branch="gh-pages"},
    @{id="html";       org="tree-sitter";             repo="tree-sitter-html";        branch="master"},
    @{id="css";        org="tree-sitter";             repo="tree-sitter-css";         branch="master"},
    @{id="json";       org="tree-sitter";             repo="tree-sitter-json";        branch="master"},
    @{id="yaml";       org="ikatyang";                repo="tree-sitter-yaml";        branch="master"},
    @{id="toml";       org="tree-sitter";             repo="tree-sitter-toml";        branch="master"},
    @{id="markdown";   org="tree-sitter-grammars";    repo="tree-sitter-markdown";    branch="split_parser"},
    @{id="vim";        org="tree-sitter-grammars";    repo="tree-sitter-vim";         branch="master"},
    @{id="clojure";    org="sogaiu";                  repo="tree-sitter-clojure";     branch="master"},
    @{id="lisp";       org="tree-sitter-grammars";    repo="tree-sitter-commonlisp";  branch="master"},
    @{id="ocaml";      org="tree-sitter";             repo="tree-sitter-ocaml";       branch="master"; subdir="grammars/ocaml"},
    @{id="fsharp";     org="ionide";                  repo="tree-sitter-fsharp";      branch="master"},
    @{id="groovy";     org="murtaza64";               repo="tree-sitter-groovy";      branch="master"},
    @{id="objc";       org="amaanq";                  repo="tree-sitter-objc";        branch="master"},
    @{id="perl";       org="tree-sitter-perl";        repo="tree-sitter-perl";        branch="release"},
    @{id="protobuf";   org="coder3101";               repo="tree-sitter-proto";       branch="main"},
    @{id="verilog";    org="tree-sitter";             repo="tree-sitter-verilog";     branch="master"},
    @{id="vhdl";       org="jpt13653903";             repo="tree-sitter-vhdl";        branch="master"},
    @{id="wgsl";       org="include-yy";              repo="tree-sitter-wgsl";        branch="master"},
    @{id="pascal";     org="Isopod";                  repo="tree-sitter-pascal";      branch="master"},
    @{id="fortran";    org="stadelmanma";             repo="tree-sitter-fortran";     branch="master"},
    @{id="powershell"; org="wharflab";                repo="tree-sitter-powershell";  branch="master"},
    @{id="cmake";      org="uyha";                    repo="tree-sitter-cmake";       branch="master"},
    @{id="dockerfile"; org="camdencheek";             repo="tree-sitter-dockerfile";  branch="main"},
    @{id="graphql";    org="joowani";                 repo="tree-sitter-graphql";     branch="main"},
    @{id="elm";        org="elm-tooling";             repo="tree-sitter-elm";         branch="main"},
    @{id="nix";        org="nix-community";           repo="tree-sitter-nix";         branch="master"},
    @{id="latex";      org="latex-lsp";               repo="tree-sitter-latex";       branch="master"},
    @{id="glsl";       org="tree-sitter-grammars";    repo="tree-sitter-glsl";        branch="master"}
)

$total = $grammars.Count
$success = 0
$failed = @()

for ($i = 0; $i -lt $total; $i++) {
    $g = $grammars[$i]
    $dllName = "tree-sitter-$($g.id).dll"
    $dllPath = Join-Path $outDir $dllName

    if (Test-Path $dllPath) {
        Write-Host "[$($i+1)/$total] SKIP $($g.id) - already exists"
        $success++
        continue
    }

    Write-Host "[$($i+1)/$total] $($g.id)..."
    $url = "https://github.com/$($g.org)/$($g.repo)/archive/refs/heads/$($g.branch).zip"
    $zip = "$tmp\$($g.id).zip"

    try {
        Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing -ErrorAction Stop
        $extractDir = "$tmp\$($g.id)"
        if (Test-Path $extractDir) { Remove-Item -Path $extractDir -Recurse -Force }
        Expand-Archive -Path $zip -DestinationPath $extractDir -Force

        $baseDir = Get-ChildItem "$extractDir\$($g.repo)*" | Select-Object -First 1
        if (-not $baseDir) { throw "Extract dir not found" }

        $srcDir = $baseDir.FullName
        if ($g.subdir) { $srcDir = "$($baseDir.FullName)\$($g.subdir)" }

        # Generate parser.c from grammar.json if parser.c doesn't exist
        $parserSrc = "$srcDir\src\parser.c"
        if (-not (Test-Path $parserSrc)) {
            $grammarJson = "$srcDir\src\grammar.json"
            $grammarJs = "$srcDir\grammar.js"
            if (Test-Path $grammarJson) {
                Push-Location $srcDir
                Write-Host "  generating parser.c from grammar.json..."
                $genOut = & tree-sitter generate src/grammar.json 2>&1
                if ($LASTEXITCODE -ne 0) { throw "tree-sitter generate failed: $genOut" }
                Pop-Location
            } elseif (Test-Path $grammarJs) {
                Push-Location $srcDir
                Write-Host "  generating parser.c from grammar.js..."
                $genOut = & tree-sitter generate 2>&1
                if ($LASTEXITCODE -ne 0) { throw "tree-sitter generate failed: $genOut" }
                Pop-Location
            }
        }

        # Find parser.c
        $parserSrc = "$srcDir\src\parser.c"
        if (-not (Test-Path $parserSrc)) {
            $sub = Get-ChildItem $srcDir -Directory | Where-Object { Test-Path "$($_.FullName)\src\parser.c" } | Select-Object -First 1
            if ($sub) { $parserSrc = "$($sub.FullName)\src\parser.c" }
        }
        if (-not (Test-Path $parserSrc)) { throw "parser.c not found anywhere" }

        $incDir = "$(Split-Path $parserSrc -Parent)"
        $scannerDir = Split-Path $parserSrc -Parent

        $scannerCSrc = "$scannerDir\scanner.c"
        $scannerCppSrc = "$scannerDir\scanner.cc"
        $hasCppScanner = Test-Path $scannerCppSrc
        $hasCScanner = Test-Path $scannerCSrc

        $objDir = "$tmp\obj\$($g.id)"
        New-Item -ItemType Directory -Path $objDir -Force | Out-Null

        if ($hasCppScanner) {
            $parserObj = "$objDir\parser.o"
            $scannerObj = "$objDir\scanner.o"
            $output = & gcc -c -O2 "-I$incDir" -o $parserObj $parserSrc 2>&1
            if ($LASTEXITCODE -ne 0) { throw "gcc parser failed: $output" }
            $output = & g++ -c -O2 "-I$incDir" -o $scannerObj $scannerCppSrc 2>&1
            if ($LASTEXITCODE -ne 0) { throw "g++ scanner failed: $output" }
            $output = & g++ -shared -O2 -o "$tmp\$dllName" $parserObj $scannerObj 2>&1
            if ($LASTEXITCODE -ne 0) { throw "g++ link failed: $output" }
        } else {
            $sources = @($parserSrc)
            if ($hasCScanner) { $sources += $scannerCSrc }
            $output = & gcc -shared -O2 "-I$incDir" -o "$tmp\$dllName" $sources 2>&1
            if ($LASTEXITCODE -ne 0) { throw "compile failed: $output" }
        }

        Copy-Item -Path "$tmp\$dllName" -Destination $dllPath -Force
        $size = (Get-Item $dllPath).Length
        Write-Host "  OK ($([math]::Round($size/1024)) KB)"
        $success++
    }
    catch {
        Write-Host "  FAIL: $_"
        $failed += $g.id
    }
    finally {
        if (Test-Path $zip) { Remove-Item $zip -Force }
    }
}

Write-Host "`n=== RESULTS ==="
Write-Host "Success: $success / $total"
if ($failed.Count -gt 0) { Write-Host "Failed: $($failed -join ', ')" }
