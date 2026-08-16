using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace CodexEngine.Parser;

/// <summary>
/// Result object produced by the Polyglot LSP / Semantic Token Code Analyzer.
/// </summary>
public record LspAnalysisResult(
    string Language,
    IReadOnlyList<string> SemanticTokens,
    IReadOnlyList<string> DocumentSymbols,
    IReadOnlyList<string> StylePatterns,
    IReadOnlyList<SecurityFinding> SecurityFindings,
    double AnalysisTimeMs,
    bool FallbackUsed
);

/// <summary>
/// Polyglot analyzer communicating with persistent language server processes (Pyright, TS Server, Rust Analyzer) via stdio JSON-RPC.
/// Implements a fully persistent client lifecycle that keeps processes alive across multiple requests.
/// </summary>
public class PolyglotLspAnalyzer : IDisposable
{
    private static readonly Dictionary<string, string> LspServerCommands = new(StringComparer.OrdinalIgnoreCase)
    {
        { "python", "python -m pyright.langserver --stdio" },
        { "typescript", "typescript-language-server --stdio" },
        { "javascript", "typescript-language-server --stdio" },
        { "rust", "rust-analyzer" },
        { "go", "gopls" },
        { "java", "jdtls" },
        { "csharp", "csharp-ls" },
        { "cpp", "clangd" },
        { "c", "clangd" },
        { "objc", "clangd" },
        { "php", "phpactor language-server" },
        { "ruby", "solargraph" },
        { "swift", "sourcekit-lsp" },
        { "kotlin", "kotlin-language-server" },
        { "dart", "dart language-server" },
        { "lua", "lua-language-server" },
        { "bash", "bash-language-server" },
        { "haskell", "haskell-language-server-wrapper" },
        { "elixir", "elixir-ls" },
        { "erlang", "erlang_ls" },
        { "scala", "metals" },
        { "julia", "julia-language-server" },
        { "r", "R --slave -e 'languageserver::run()'" },
        { "zig", "zls" },
        { "solidity", "nomicfoundation-solidity-language-server" },
        { "sql", "sql-language-server" },
        { "html", "vscode-html-language-server --stdio" },
        { "css", "vscode-css-language-server --stdio" },
        { "json", "vscode-json-language-server --stdio" },
        { "yaml", "yaml-language-server --stdio" },
        { "toml", "taplo lsp stdio" },
        { "markdown", "markdown-language-server" },
        { "vim", "vim-language-server" },
        { "clojure", "clojure-lsp" },
        { "lisp", "cl-lsp" },
        { "ocaml", "ocamllsp" },
        { "fsharp", "fsac" },
        { "groovy", "groovy-language-server" },
        { "perl", "perlnavigator" },
        { "protobuf", "protols" },
        { "verilog", "svls" },
        { "vhdl", "vhdl-ls" },
        { "pascal", "pascal-language-server" },
        { "fortran", "fortran-language-server" },
        { "powershell", "powershell-language-server" },
        { "cmake", "cmake-language-server" },
        { "dockerfile", "dockerfile-language-server-nodejs" },
        { "graphql", "graphql-language-service-server" },
        { "elm", "elm-language-server" },
        { "nix", "nil" },
        { "latex", "texlab" },
        { "glsl", "glsl-language-server" }
    };

    private readonly ConcurrentDictionary<string, Process> _activeProcesses = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Stream> _stdinStreams = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, Stream> _stdoutStreams = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _lock = new(1, 1);
    private int _requestId = 1;

    public async Task<LspAnalysisResult> AnalyzeAsync(
        string filePath,
        string codeContent,
        string? projectPath = null,
        CancellationToken cancellationToken = default)
    {
        var stopwatch = Stopwatch.StartNew();
        string extension = Path.GetExtension(filePath).ToLowerInvariant();
        string fileName = Path.GetFileName(filePath);
        string language = string.IsNullOrEmpty(extension)
            ? DetectByFileName(fileName)
            : DetectLanguage(extension);

        if (string.IsNullOrEmpty(codeContent))
        {
            return new LspAnalysisResult(language, Array.Empty<string>(), Array.Empty<string>(), Array.Empty<string>(), Array.Empty<SecurityFinding>(), 0, false);
        }

        try
        {
            if (LspServerCommands.TryGetValue(language, out string? serverCmd))
            {
                var lspResult = await TryAnalyzeWithPersistentLspAsync(language, serverCmd, filePath, codeContent, projectPath, cancellationToken).ConfigureAwait(false);
                if (lspResult != null)
                {
                    stopwatch.Stop();
                    return lspResult with { AnalysisTimeMs = stopwatch.ElapsedMilliseconds };
                }
            }
        }
        catch
        {
            // Fail gracefully and use fallback
        }

        // Managed semantic token fallback analyzer
        var fallbackResult = AnalyzeManagedSemanticTokens(language, filePath, codeContent);
        stopwatch.Stop();
        return fallbackResult with { AnalysisTimeMs = stopwatch.ElapsedMilliseconds, FallbackUsed = true };
    }

    private static string DetectByFileName(string fileName) => fileName.ToLowerInvariant() switch
    {
        "dockerfile" => "dockerfile",
        "makefile" or "gnumakefile" => "generic",
        _ => "generic"
    };

    private static string DetectLanguage(string extension) => extension switch
    {
        ".py" or ".pyw" or ".ipynb" => "python",
        ".ts" or ".tsx" => "typescript",
        ".js" or ".jsx" or ".mjs" or ".cjs" => "javascript",
        ".rs" => "rust",
        ".go" => "go",
        ".java" or ".jav" => "java",
        ".cs" => "csharp",
        ".cpp" or ".cc" or ".cxx" or ".hpp" or ".hh" => "cpp",
        ".c" or ".h" => "c",
        ".m" or ".mm" => "objc",
        ".php" or ".phtml" => "php",
        ".rb" or ".rake" => "ruby",
        ".swift" => "swift",
        ".kt" or ".kts" => "kotlin",
        ".dart" => "dart",
        ".lua" => "lua",
        ".sh" or ".bash" or ".zsh" => "bash",
        ".hs" or ".lhs" => "haskell",
        ".ex" or ".exs" => "elixir",
        ".erl" or ".hrl" => "erlang",
        ".scala" or ".sc" => "scala",
        ".jl" => "julia",
        ".r" or ".R" => "r",
        ".zig" => "zig",
        ".sol" => "solidity",
        ".sql" => "sql",
        ".html" or ".htm" => "html",
        ".css" or ".scss" or ".less" => "css",
        ".json" => "json",
        ".yaml" or ".yml" => "yaml",
        ".toml" => "toml",
        ".md" or ".markdown" => "markdown",
        ".vim" => "vim",
        ".clj" or ".cljs" => "clojure",
        ".lisp" or ".lsp" => "lisp",
        ".ml" or ".mli" => "ocaml",
        ".fs" or ".fsi" or ".fsx" => "fsharp",
        ".groovy" or ".gvy" => "groovy",
        ".pl" or ".pm" => "perl",
        ".proto" => "protobuf",
        ".v" or ".sv" => "verilog",
        ".vhd" or ".vhdl" => "vhdl",
        ".wgsl" => "wgsl",
        ".pas" or ".pp" => "pascal",
        ".f90" or ".f03" or ".f" => "fortran",
        ".ps1" or ".psm1" => "powershell",
        ".cmake" => "cmake",
        ".graphql" or ".gql" => "graphql",
        ".elm" => "elm",
        ".nix" => "nix",
        ".tex" => "latex",
        ".glsl" or ".vert" or ".frag" => "glsl",
        "dockerfile" => "dockerfile",
        _ => "generic"
    };

    /// <summary>
    /// Communicates with a persistent language server process, ensuring handshake is run once,
    /// and sending requests without killing the process between calls.
    /// </summary>
    private async Task<LspAnalysisResult?> TryAnalyzeWithPersistentLspAsync(
        string language,
        string serverCmd,
        string filePath,
        string codeContent,
        string? projectPath,
        CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (!_activeProcesses.TryGetValue(language, out var process) || process.HasExited)
            {
                // Clean old references if present
                CleanupLanguageServer(language);

                // Start new process
                string[] parts = serverCmd.Split(' ', 2);
                string fileName = parts[0];
                string args = parts.Length > 1 ? parts[1] : string.Empty;

                var psi = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = args,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    WorkingDirectory = projectPath ?? Directory.GetCurrentDirectory()
                };

                process = new Process { StartInfo = psi };
                if (!process.Start()) return null;

                _activeProcesses[language] = process;
                _stdinStreams[language] = process.StandardInput.BaseStream;
                _stdoutStreams[language] = process.StandardOutput.BaseStream;

                // Run initialization handshake (only once per process lifetime)
                using var initCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                initCts.CancelAfter(TimeSpan.FromSeconds(10));

                int initId = Interlocked.Increment(ref _requestId);
                string initJson = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0",
                    id = initId,
                    method = "initialize",
                    @params = new
                    {
                        processId = Environment.ProcessId,
                        rootUri = $"file:///{projectPath?.Replace('\\', '/') ?? Directory.GetCurrentDirectory().Replace('\\', '/')}",
                        capabilities = new { }
                    }
                });

                var stdin = _stdinStreams[language];
                var stdout = _stdoutStreams[language];

                await WriteJsonRpcMessageAsync(stdin, initJson, initCts.Token).ConfigureAwait(false);
                string initResponse = await ReadJsonRpcMessageAsync(stdout, initCts.Token).ConfigureAwait(false);

                if (string.IsNullOrEmpty(initResponse))
                {
                    CleanupLanguageServer(language);
                    return null;
                }

                string initializedJson = JsonSerializer.Serialize(new
                {
                    jsonrpc = "2.0",
                    method = "initialized",
                    @params = new { }
                });
                await WriteJsonRpcMessageAsync(stdin, initializedJson, initCts.Token).ConfigureAwait(false);
            }

            var activeStdin = _stdinStreams[language];
            var activeStdout = _stdoutStreams[language];

            using var requestCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            requestCts.CancelAfter(TimeSpan.FromSeconds(10));

            // Notify file open
            string openJson = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                method = "textDocument/didOpen",
                @params = new
                {
                    textDocument = new { uri = $"file:///{filePath.Replace('\\', '/')}", languageId = language, version = 1, text = codeContent }
                }
            });
            await WriteJsonRpcMessageAsync(activeStdin, openJson, requestCts.Token).ConfigureAwait(false);

            // Request symbols
            int symId = Interlocked.Increment(ref _requestId);
            string symbolJson = JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0",
                id = symId,
                method = "textDocument/documentSymbol",
                @params = new
                {
                    textDocument = new { uri = $"file:///{filePath.Replace('\\', '/')}" }
                }
            });
            await WriteJsonRpcMessageAsync(activeStdin, symbolJson, requestCts.Token).ConfigureAwait(false);

            string symbolResponse = await ReadJsonRpcMessageAsync(activeStdout, requestCts.Token).ConfigureAwait(false);

            var symbolsList = new List<string>();
            if (!string.IsNullOrEmpty(symbolResponse))
            {
                using var doc = JsonDocument.Parse(symbolResponse);
                if (doc.RootElement.TryGetProperty("result", out var resultEl) && resultEl.ValueKind == JsonValueKind.Array)
                {
                    foreach (var item in resultEl.EnumerateArray())
                    {
                        if (item.TryGetProperty("name", out var nameProp))
                            symbolsList.Add(nameProp.GetString() ?? string.Empty);
                    }
                }
            }

            var fallbackSymbols = AnalyzeManagedSemanticTokens(language, filePath, codeContent);
            return fallbackSymbols with { DocumentSymbols = symbolsList.Count > 0 ? symbolsList : fallbackSymbols.DocumentSymbols, FallbackUsed = false };
        }
        catch
        {
            CleanupLanguageServer(language);
            return null;
        }
        finally
        {
            _lock.Release();
        }
    }

    private void CleanupLanguageServer(string language)
    {
        if (_activeProcesses.TryRemove(language, out var process))
        {
            try { if (!process.HasExited) process.Kill(true); } catch { }
            process.Dispose();
        }
        _stdinStreams.TryRemove(language, out _);
        _stdoutStreams.TryRemove(language, out _);
    }

    private static async Task WriteJsonRpcMessageAsync(Stream stream, string jsonPayload, CancellationToken ct)
    {
        byte[] bytes = Encoding.UTF8.GetBytes(jsonPayload);
        string headers = $"Content-Length: {bytes.Length}\r\n\r\n";
        byte[] headerBytes = Encoding.ASCII.GetBytes(headers);

        await stream.WriteAsync(headerBytes, ct).ConfigureAwait(false);
        await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }

    private static async Task<string> ReadJsonRpcMessageAsync(Stream stream, CancellationToken ct)
    {
        var headerBuilder = new StringBuilder();
        int b;
        while ((b = stream.ReadByte()) != -1)
        {
            char c = (char)b;
            headerBuilder.Append(c);
            if (headerBuilder.ToString().EndsWith("\r\n\r\n"))
                break;
        }

        string headers = headerBuilder.ToString();
        var match = Regex.Match(headers, @"Content-Length:\s*(\d+)", RegexOptions.IgnoreCase);
        if (!match.Success) return string.Empty;

        int contentLength = int.Parse(match.Groups[1].Value);
        byte[] buffer = new byte[contentLength];
        int bytesRead = 0;
        while (bytesRead < contentLength)
        {
            int read = await stream.ReadAsync(buffer.AsMemory(bytesRead, contentLength - bytesRead), ct).ConfigureAwait(false);
            if (read == 0) break;
            bytesRead += read;
        }

        return Encoding.UTF8.GetString(buffer, 0, bytesRead);
    }

    private static LspAnalysisResult AnalyzeManagedSemanticTokens(string language, string filePath, string codeContent)
    {
        var semanticTokens = new List<string>();
        var documentSymbols = new List<string>();
        var stylePatterns = new List<string>();
        var securityFindings = new List<SecurityFinding>();

        var lines = codeContent.Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None);

        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i];
            string trimmed = line.Trim();
            int lineNumber = i + 1;

            if (string.IsNullOrEmpty(trimmed)) continue;

            // Check for hardcoded secrets in any language
            bool isSecret = false;
            string textLower = trimmed.ToLowerInvariant();
            if ((textLower.Contains("password") || 
                 textLower.Contains("secret") || 
                 textLower.Contains("apikey") || 
                 textLower.Contains("api_key") || 
                 textLower.Contains("bearer") || 
                 textLower.Contains("akia") || 
                 textLower.Contains("token")) &&
                (trimmed.Contains("'") || trimmed.Contains("\"")))
            {
                isSecret = true;
            }

            if (isSecret)
            {
                securityFindings.Add(new SecurityFinding(
                    "SEC001_HARDCODED_SECRET", 
                    $"Potential hardcoded secret or credentials detected at line {lineNumber}", 
                    lineNumber, 
                    "High", 
                    language, 
                    filePath, 
                    null, 
                    AnalysisReality.Heuristic, 
                    0.80
                ));
            }

            if (language == "python")
            {
                if (trimmed.StartsWith("def ") || trimmed.StartsWith("async def "))
                {
                    string funcName = Regex.Match(trimmed, @"def\s+([a-zA-Z0-9_]+)").Groups[1].Value;
                    if (!string.IsNullOrEmpty(funcName)) documentSymbols.Add($"Function:{funcName}");
                    semanticTokens.Add("keyword:def");
                }
                if (trimmed.Contains("async def ")) stylePatterns.Add("async_await");
                if (trimmed.StartsWith("@dataclass")) stylePatterns.Add("dataclass");
                if (Regex.IsMatch(trimmed, @"\b(eval|exec)\s*\("))
                {
                    securityFindings.Add(new SecurityFinding("SEC004_INSECURE_EVAL", $"Insecure dynamic code execution (eval/exec) at line {lineNumber}", lineNumber, "Critical", "python", filePath));
                }
            }
            else if (language == "typescript" || language == "javascript")
            {
                if (trimmed.StartsWith("interface "))
                {
                    string ifaceName = Regex.Match(trimmed, @"interface\s+([a-zA-Z0-9_]+)").Groups[1].Value;
                    if (!string.IsNullOrEmpty(ifaceName)) documentSymbols.Add($"Interface:{ifaceName}");
                    stylePatterns.Add("interface_vs_type");
                }
                if (trimmed.Contains("async ") || trimmed.Contains("await ")) stylePatterns.Add("async_await");
                if (Regex.IsMatch(trimmed, @"(?i)select\s+.*\s+from\s+.*['""]\s*\+"))
                {
                    securityFindings.Add(new SecurityFinding("SEC002_SQL_INJECTION", $"Dynamic SQL string concatenation at line {lineNumber}", lineNumber, "High", "typescript", filePath));
                }
            }
            else if (language == "rust")
            {
                if (trimmed.StartsWith("fn ") || trimmed.StartsWith("pub fn ") || trimmed.StartsWith("async fn "))
                {
                    string fnName = Regex.Match(trimmed, @"fn\s+([a-zA-Z0-9_]+)").Groups[1].Value;
                    if (!string.IsNullOrEmpty(fnName)) documentSymbols.Add($"Function:{fnName}");
                }
                if (trimmed.Contains("async fn ") || trimmed.Contains("tokio::")) stylePatterns.Add("tokio_async");
                if (trimmed.StartsWith("unsafe ") || trimmed.Contains("unsafe {"))
                {
                    securityFindings.Add(new SecurityFinding("SEC005_UNSAFE_BLOCK", $"Unsafe memory operation block at line {lineNumber}", lineNumber, "Medium", "rust", filePath));
                }
            }
        }

        return new LspAnalysisResult(
            Language: language,
            SemanticTokens: semanticTokens.Distinct().ToList(),
            DocumentSymbols: documentSymbols.Distinct().ToList(),
            StylePatterns: stylePatterns.Distinct().ToList(),
            SecurityFindings: securityFindings,
            AnalysisTimeMs: 0,
            FallbackUsed: true
        );
    }

    public void Dispose()
    {
        foreach (var lang in _activeProcesses.Keys)
        {
            CleanupLanguageServer(lang);
        }
        _lock.Dispose();
    }
}
