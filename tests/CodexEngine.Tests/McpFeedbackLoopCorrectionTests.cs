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
/// Proves that the MCP server response successfully guides an AI agent to correct code.
/// 1. AI writes code with a missing declaration.
/// 2. MCP analyze_file_deep returns an UNPROVEN verdict.
/// 3. AI reads this verdict, parses the missing method, appends it to correct the code.
/// 4. MCP re-analyzes and verifies the corrected state (elevated / resolved).
/// </summary>
public class McpFeedbackLoopCorrectionTests
{
    private readonly ITestOutputHelper _output;

    public McpFeedbackLoopCorrectionTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public async Task McpFeedbackLoop_DetectsUnprovenCall_GuidesAiToAppendDeclaration_VerifiesCorrection()
    {
        // 1. Setup paths
        string baseDir = AppContext.BaseDirectory;
        string exePath = Path.Combine(baseDir, "Bennu.exe");
        if (!File.Exists(exePath))
        {
            exePath = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "src", "CodexEngine", "bin", "Debug", "net8.0-windows", "Bennu.exe"));
        }

        Assert.True(File.Exists(exePath), $"Bennu must exist at: {exePath}");

        string tempProject = Path.Combine(Path.GetTempPath(), $"mcp_correction_loop_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProject);

        string targetFilePath = Path.Combine(tempProject, "app.py");

        // Step 1: Write code containing a call to a missing method "execute_query"
        string brokenCode = @"
def start_pipeline():
    # Call to an undeclared method
    execute_query()
";
        File.WriteAllText(targetFilePath, brokenCode);

        // 2. Start MCP server in Stdio mode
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
            if (args.Data != null) stderrLogs.AppendLine(args.Data);
        };

        bool started = process.Start();
        Assert.True(started);
        process.BeginErrorReadLine();

        try
        {
            // Initialize handshake
            var initReq = new
            {
                jsonrpc = "2.0",
                id = 1,
                method = "initialize",
                @params = new
                {
                    protocolVersion = "2024-11-05",
                    capabilities = new { },
                    clientInfo = new { name = "CorrectionLoopTester", version = "1.0" }
                }
            };
            await WriteJsonRpc(process.StandardInput, initReq);
            await ReadJsonRpcResponseWithId(process.StandardOutput, 1);

            // Step 2: Call analyze_file_deep on broken code
            var toolCall1 = new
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
                        codeContent = brokenCode
                    }
                }
            };

            _output.WriteLine("Sending broken code for MCP deep analysis...");
            await WriteJsonRpc(process.StandardInput, toolCall1);
            string response1 = await ReadJsonRpcResponseWithId(process.StandardOutput, 2);
            _output.WriteLine($"MCP Response 1:\n{response1}");

            // Verify MCP returns a CognitiveVerdict showing UNPROVEN for execute_query
            Assert.Contains("UNPROVEN", response1);
            Assert.Contains("execute_query", response1);

            // 3. Simulate AI correction:
            // The AI parses the response, extracts that "execute_query" is UNPROVEN,
            // and appends the missing definition to the file.
            _output.WriteLine("Simulating AI correction: Appending 'def execute_query(): pass'...");
            string correctedCode = @"
def start_pipeline():
    # Call to execute_query
    execute_query()

def execute_query():
    pass
";
            File.WriteAllText(targetFilePath, correctedCode); // Save corrected file to disk

            // Step 3: Call analyze_file_deep again on corrected code
            var toolCall2 = new
            {
                jsonrpc = "2.0",
                id = 3,
                method = "tools/call",
                @params = new
                {
                    name = "analyze_file_deep",
                    arguments = new
                    {
                        filePath = targetFilePath,
                        codeContent = correctedCode
                    }
                }
            };

            _output.WriteLine("Sending corrected code for MCP deep analysis...");
            await WriteJsonRpc(process.StandardInput, toolCall2);
            string response2 = await ReadJsonRpcResponseWithId(process.StandardOutput, 3);
            _output.WriteLine($"MCP Response 2:\n{response2}");

            // Verify that the code has been re-evaluated and the UNPROVEN claim is gone or elevated
            Assert.Contains("PROBABLE", response2); // Binding exists now -> Static status becomes PROBABLE
            Assert.DoesNotContain("\"Status\": \"UNPROVEN\"", response2); // No longer unproven
        }
        finally
        {
            process.Kill();
            await process.WaitForExitAsync();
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
                throw new EndOfStreamException("Process stdout closed before receiving expected JSON-RPC response.");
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
            }
            catch (JsonException)
            {
                // Skip non-JSON or logging contamination
            }
        }
    }
}
