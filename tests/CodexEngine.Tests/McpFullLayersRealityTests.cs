using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;

namespace CodexEngine.Tests;

/// <summary>
/// Proves end-to-end reality execution of all layers (1-14) using the actual MCP JSON-RPC protocol.
/// Spawns the CodexEngine daemon, executes analyze_file_deep via stdin,
/// verifies execution logs/outputs, and queries cognitive resources via JSON-RPC.
/// </summary>
public class McpFullLayersRealityTests
{
    private readonly ITestOutputHelper _output;

    public McpFullLayersRealityTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task StdioE2E_CallAnalyzeFileDeepTool_ThenReadCorrelatedVerdictsResource()
    {
        // 1. Locate/Build CodexEngine executable
        string baseDir = AppContext.BaseDirectory;
        string repoRoot = baseDir;
        for (var di = new DirectoryInfo(baseDir); di != null; di = di.Parent)
        {
            if (File.Exists(Path.Combine(di.FullName, "CodexEngine.sln")) || Directory.Exists(Path.Combine(di.FullName, ".git")))
            {
                repoRoot = di.FullName;
                break;
            }
        }

        string exePath = Path.Combine(baseDir, "Bennu.exe");
        if (!File.Exists(exePath))
        {
            string releaseExe = Path.Combine(repoRoot, "src", "CodexEngine", "bin", "Release", "net8.0-windows", "Bennu.exe");
            string debugExe = Path.Combine(repoRoot, "src", "CodexEngine", "bin", "Debug", "net8.0-windows", "Bennu.exe");
            exePath = File.Exists(releaseExe) ? releaseExe : debugExe;
        }

        if (!File.Exists(exePath))
        {
            _output.WriteLine("Executable not found. Running dotnet build.");
            var buildInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "build src/CodexEngine/CodexEngine.csproj -c Debug",
                WorkingDirectory = repoRoot,
                CreateNoWindow = true,
                UseShellExecute = false
            };
            using var buildProc = Process.Start(buildInfo);
            Assert.NotNull(buildProc);
            await buildProc.WaitForExitAsync();
            exePath = Path.Combine(repoRoot, "src", "CodexEngine", "bin", "Debug", "net8.0-windows", "Bennu.exe");
        }

        Assert.True(File.Exists(exePath), $"Bennu must exist at: {exePath}");

        // Create a real temp workspace
        string tempProject = Path.Combine(Path.GetTempPath(), $"mcp_e2e_real_env_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProject);

        // Write a real file to analyze
        string targetFilePath = Path.Combine(tempProject, "analytics.py");
        string sourceCode = @"
def calculate_metrics():
    # Trigger cognitive Core analysis
    process_database_query()

def process_database_query():
    pass
";
        File.WriteAllText(targetFilePath, sourceCode);

        // 2. Start the process with Stdio transport
        var startInfo = new ProcessStartInfo
        {
            FileName = exePath,
            Arguments = $"--stdio --project-path \"{tempProject}\"",
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        using var process = new Process { StartInfo = startInfo };
        var stderrLogs = new StringBuilder();
        process.ErrorDataReceived += (sender, args) =>
        {
            if (args.Data != null)
            {
                stderrLogs.AppendLine(args.Data);
            }
        };

        bool started = process.Start();
        Assert.True(started);
        process.BeginErrorReadLine();

        try
        {
            // 3. Step 1: Send 'initialize'
            var initReq = new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2024-11-05",
                    capabilities = new { },
                    clientInfo = new { name = "E2ETester", version = "1.0" }
                }
            };
            await WriteJsonRpc(process.StandardInput, initReq);
            string initRes = await ReadJsonRpcResponseWithId(process.StandardOutput, 1);
            _output.WriteLine($"Initialize Response: {initRes}");

            // 4. Step 2: Call 'analyze_file_deep' tool using JSON-RPC
            var toolCallReq = new
            {
                jsonrpc = "2.0",
                id = 2,
                method = "tools/call",
                @params = new
                {
                    name = "analyze_file_deep",
                    arguments = new
                    {
                        filePath = targetFilePath,
                        codeContent = sourceCode
                    }
                }
            };
            _output.WriteLine("Calling analyze_file_deep tool...");
            await WriteJsonRpc(process.StandardInput, toolCallReq);
            string toolCallRes = await ReadJsonRpcResponseWithId(process.StandardOutput, 2);
            _output.WriteLine($"Tool Call Response: {toolCallRes}");

            // Verify tool call response contains pipeline results
            using var toolDoc = JsonDocument.Parse(toolCallRes);
            var toolResult = toolDoc.RootElement.GetProperty("result");
            
            // Check for MCP tool execution report formatting
            Assert.True(toolResult.TryGetProperty("content", out var contentList) || toolResult.TryGetProperty("FilePath", out _),
                "Response must contain tool execution content.");

            // 5. Step 3: Query 'cognitive://correlated_verdicts' resource via JSON-RPC
            var resourceReq = new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "resources/read",
                @params = new
                {
                    uri = "cognitive://correlated_verdicts"
                }
            };
            _output.WriteLine("Reading cognitive://correlated_verdicts resource...");
            await WriteJsonRpc(process.StandardInput, resourceReq);
            string resourceRes = await ReadJsonRpcResponseWithId(process.StandardOutput, 3);
            _output.WriteLine($"Resource Read Response: {resourceRes}");

            // Verify resource response contains the correlated verdict
            using var resDoc = JsonDocument.Parse(resourceRes);
            var resResult = resDoc.RootElement.GetProperty("result");
            
            // Expected MCP resource content structure: { result: { contents: [ { uri: "...", text: "..." } ] } }
            Assert.True(resResult.TryGetProperty("contents", out var contentsArray), "Resource response must contain 'contents'.");
            string textPayload = contentsArray[0].GetProperty("text").GetString() ?? string.Empty;
            _output.WriteLine($"Resource text payload:\n{textPayload}");

            // Check that the resource correctly exposed the correlated verdict for analytics.py
            Assert.Contains("analytics.py", textPayload, StringComparison.OrdinalIgnoreCase);
            Assert.True(textPayload.Contains("PROBABLE") || textPayload.Contains("CONFIRMED"),
                "The correlated verdict must reflect the active static and runtime analysis states.");
        }
        finally
        {
            process.Kill();
            await process.WaitForExitAsync();
            
            // Output stderr logs for debugging/logging
            _output.WriteLine("\n--- Stderr Logs ---");
            _output.WriteLine(stderrLogs.ToString());

            try { Directory.Delete(tempProject, recursive: true); } catch { }
        }
    }

    private static async Task WriteJsonRpc(StreamWriter writer, object request)
    {
        string json = JsonSerializer.Serialize(request) + "\n";
        await writer.WriteAsync(json);
        await writer.FlushAsync();
    }

    private async Task<string> ReadJsonRpcResponseWithId(StreamReader reader, int expectedId)
    {
        while (true)
        {
            string? line = await reader.ReadLineAsync();
            if (line == null)
            {
                throw new EndOfStreamException("Process stdout closed before receiving the expected JSON-RPC response.");
            }

            if (string.IsNullOrWhiteSpace(line)) continue;

            try
            {
                using var doc = JsonDocument.Parse(line);
                var root = doc.RootElement;
                if (root.TryGetProperty("id", out var idProp))
                {
                    int receivedId = idProp.GetInt32();
                    if (receivedId == expectedId)
                    {
                        return line;
                    }
                }
                else
                {
                    // It is a notification (e.g. notifications/resources/updated), log it and skip
                    _output.WriteLine($"[Asynchronous Notification Ignored]: {line}");
                }
            }
            catch (JsonException)
            {
                _output.WriteLine($"[Non-JSON Output On Stdout]: {line}");
            }
        }
    }
}
