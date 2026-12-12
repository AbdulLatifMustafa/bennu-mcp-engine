using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Server;
using Xunit;
using Xunit.Abstractions;

namespace CodexEngine.Tests;

public class McpConnectionIntegrationTests
{
    private readonly ITestOutputHelper _output;

    public McpConnectionIntegrationTests(ITestOutputHelper output)
    {
        _output = output;
        
        // Print available McpServer transport methods
        try
        {
            var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
            Microsoft.Extensions.DependencyInjection.McpServerServiceCollectionExtensions.AddMcpServer(services)
                .WithStdioServerTransport();

            _output.WriteLine("=== ServiceCollection Registrations for AddMcpServer().WithStdioServerTransport() ===");
            foreach (var sd in services)
            {
                _output.WriteLine($"ServiceType: {sd.ServiceType.FullName} | ImplementationType: {sd.ImplementationType?.FullName} | Lifetime: {sd.Lifetime}");
            }
        }
        catch (Exception ex)
        {
            _output.WriteLine($"DI Inspection error: {ex}");
        }
    }

    [Fact]
    public async Task StdioLaunch_SendInitializeRequest_ReturnsValidMcpResponse()
    {
        // 1. Locate the compiled executable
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
            _output.WriteLine($"Executable not found at {exePath}. Attempting to run dotnet build first.");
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

        _output.WriteLine($"Using Bennu executable path: {exePath}");
        Assert.True(File.Exists(exePath), $"Bennu executable must exist at: {exePath}");

        // Create a temporary project path for the daemon to watch
        string tempProject = Path.Combine(Path.GetTempPath(), $"mcp_stdio_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProject);

        // 2. Start the process with --stdio and --project-path args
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
        
        // Track stderr to ensure logs are outputted there instead of stdout
        var stderrBuilder = new StringBuilder();
        process.ErrorDataReceived += (sender, args) =>
        {
            if (args.Data != null)
            {
                stderrBuilder.AppendLine(args.Data);
            }
        };

        _output.WriteLine("Launching CodexEngine daemon process...");
        bool started = process.Start();
        Assert.True(started, "Failed to start the CodexEngine process.");

        process.BeginErrorReadLine();

        // 3. Prepare standard MCP 'initialize' JSON-RPC request
        var initializeRequest = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new
            {
                protocolVersion = "2024-11-05",
                capabilities = new { },
                clientInfo = new
                {
                    name = "McpConnectionIntegrationTestClient",
                    version = "1.0.0"
                }
            }
        };

        string requestJson = JsonSerializer.Serialize(initializeRequest) + "\n";
        _output.WriteLine($"Sending JSON-RPC request:\n{requestJson}");

        // Write request to standard input
        await process.StandardInput.WriteAsync(requestJson);
        await process.StandardInput.FlushAsync();

        // 4. Read response from standard output
        _output.WriteLine("Awaiting JSON-RPC response from stdout...");
        
        // Read stdout line-by-line. The first output should be the JSON-RPC response.
        var stdoutTask = process.StandardOutput.ReadLineAsync();
        var completedTask = await Task.WhenAny(stdoutTask, Task.Delay(8000));

        if (completedTask != stdoutTask)
        {
            // Timeout reached
            process.Kill();
            string errLogs = stderrBuilder.ToString();
            _output.WriteLine($"Test timed out. Stderr logs:\n{errLogs}");
            throw new TimeoutException("The MCP server did not respond to the initialize request within 8 seconds.");
        }

        string? responseJson = await stdoutTask;
        if (responseJson != null && responseJson.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
        {
            await process.StandardOutput.ReadLineAsync(); // empty line
            responseJson = await process.StandardOutput.ReadLineAsync(); // payload line
        }
        _output.WriteLine($"Received JSON-RPC response:\n{responseJson}");

        // 5. Cleanly shut down the server by sending exit/initialized signals or just killing
        process.Kill();
        await process.WaitForExitAsync();

        // 6. Assertions on JSON-RPC response correctness
        Assert.NotNull(responseJson);
        Assert.NotEmpty(responseJson);

        // Verify that the response is valid JSON-RPC
        using var jsonDoc = JsonDocument.Parse(responseJson);
        var root = jsonDoc.RootElement;
        
        Assert.True(root.TryGetProperty("jsonrpc", out var jsonrpc), "Response missing 'jsonrpc' property.");
        Assert.Equal("2.0", jsonrpc.GetString());

        Assert.True(root.TryGetProperty("id", out var id), "Response missing 'id' property.");
        Assert.Equal(1, id.GetInt32());

        Assert.True(root.TryGetProperty("result", out var result), "Response missing 'result' property.");
        
        // Verify server capabilities and info
        Assert.True(result.TryGetProperty("protocolVersion", out var protoVer), "Result missing 'protocolVersion'.");
        Assert.Equal("2024-11-05", protoVer.GetString());

        Assert.True(result.TryGetProperty("serverInfo", out var serverInfo), "Result missing 'serverInfo'.");
        Assert.True(serverInfo.TryGetProperty("name", out var serverName), "serverInfo missing 'name'.");
        _output.WriteLine($"Connected to MCP Server: {serverName.GetString()}");

        // Clean up temp directory
        try { Directory.Delete(tempProject, recursive: true); } catch { }
    }

    [Fact]
    public async Task StdioLaunch_SendRememberWithoutAccepted_ExecutesSuccessfully()
    {
        string baseDir = AppContext.BaseDirectory;
        string exePath = Path.Combine(baseDir, "Bennu.exe");
        if (!File.Exists(exePath))
        {
            exePath = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "src", "CodexEngine", "bin", "Debug", "net8.0-windows", "Bennu.exe"));
        }

        string tempProject = Path.Combine(Path.GetTempPath(), $"mcp_remember_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProject);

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
        process.Start();

        // 1. Send initialize
        var initReq = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new { protocolVersion = "2024-11-05", capabilities = new { }, clientInfo = new { name = "TestClient", version = "1.0" } }
        };
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(initReq));
        await process.StandardInput.FlushAsync();
        string? initResp = await process.StandardOutput.ReadLineAsync();
        Assert.NotNull(initResp);

        // 2. Send tools/call for 'remember' without passing 'accepted' (should default to true)
        var callReq = new
        {
            jsonrpc = "2.0",
            id = 2,
            method = "tools/call",
            @params = new
            {
                name = "remember",
                arguments = new
                {
                    dimension = "style_tabs_vs_spaces"
                }
            }
        };
        await process.StandardInput.WriteLineAsync(JsonSerializer.Serialize(callReq));
        await process.StandardInput.FlushAsync();

        string? callResp = null;
        for (int i = 0; i < 15; i++)
        {
            string? line = await process.StandardOutput.ReadLineAsync();
            if (line != null && line.Contains("\"id\":2"))
            {
                callResp = line;
                break;
            }
        }

        _output.WriteLine($"Remember tool response: {callResp}");
        Assert.NotNull(callResp);
        Assert.Contains("style_tabs_vs_spaces", callResp);

        process.Kill();
        await process.WaitForExitAsync();
        try { Directory.Delete(tempProject, recursive: true); } catch { }
    }

    [Fact]
    public async Task StdioLaunch_SendContentLengthFramedRequest_ReturnsValidContentLengthResponse()
    {
        string baseDir = AppContext.BaseDirectory;
        string exePath = Path.Combine(baseDir, "Bennu.exe");
        if (!File.Exists(exePath))
        {
            exePath = Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "src", "CodexEngine", "bin", "Debug", "net8.0-windows", "Bennu.exe"));
        }

        string tempProject = Path.Combine(Path.GetTempPath(), $"mcp_content_length_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempProject);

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
        process.Start();

        var initReq = new
        {
            jsonrpc = "2.0",
            id = 1,
            method = "initialize",
            @params = new { protocolVersion = "2024-11-05", capabilities = new { }, clientInfo = new { name = "ContentLengthClient", version = "1.0" } }
        };

        string payload = JsonSerializer.Serialize(initReq);
        byte[] payloadBytes = Encoding.UTF8.GetBytes(payload);
        string framedRequest = $"Content-Length: {payloadBytes.Length}\r\n\r\n{payload}";

        _output.WriteLine($"Sending Content-Length framed request:\n{framedRequest}");
        await process.StandardInput.WriteAsync(framedRequest);
        await process.StandardInput.FlushAsync();

        // Read response header
        var headerLineTask = process.StandardOutput.ReadLineAsync();
        var completedTask = await Task.WhenAny(headerLineTask, Task.Delay(8000));
        Assert.Equal(headerLineTask, completedTask);

        string? headerLine = await headerLineTask;
        _output.WriteLine($"Received response line 1: {headerLine}");
        Assert.NotNull(headerLine);
        Assert.StartsWith("Content-Length:", headerLine, StringComparison.OrdinalIgnoreCase);

        // Read blank line
        string? blankLine = await process.StandardOutput.ReadLineAsync();
        Assert.Equal("", blankLine);

        // Parse content length
        int len = int.Parse(headerLine.Substring("Content-Length:".Length).Trim());
        char[] jsonBuf = new char[len];
        int readBytes = await process.StandardOutput.ReadAsync(jsonBuf, 0, len);
        string responseJson = new string(jsonBuf, 0, readBytes);
        _output.WriteLine($"Received Content-Length framed response payload:\n{responseJson}");

        Assert.Contains("\"protocolVersion\":\"2024-11-05\"", responseJson);

        process.Kill();
        await process.WaitForExitAsync();
        try { Directory.Delete(tempProject, recursive: true); } catch { }
    }
}

