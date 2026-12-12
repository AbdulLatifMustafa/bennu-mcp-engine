using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CodexEngine.Core;
using Xunit;
using Xunit.Abstractions;

[assembly: CollectionBehavior(DisableTestParallelization = true)]

namespace CodexEngine.Tests;

public class EngineLogStreamTest
{
    private readonly ITestOutputHelper _output;

    public EngineLogStreamTest(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TestEngineLogStream_FormatsMessagesWithConsistentTimestampPrefix()
    {
        string? receivedLog = null;

        Action<string> handler = msg =>
        {
            if (msg.Contains("Active real-time monitoring on workspace"))
            {
                receivedLog = msg;
            }
        };
        EngineLogStream.OnLog += handler;

        try
        {
            EngineLogStream.Log("[FileWatcher] Active real-time monitoring on workspace");

            Assert.NotNull(receivedLog);
            _output.WriteLine($"Logged Output: {receivedLog}");

            var regex = new Regex(@"^\[\d{2}:\d{2}:\d{2}\] \[FileWatcher\] Active real-time monitoring on workspace$");
            Assert.Matches(regex, receivedLog);
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }

    [Fact]
    public void TestEngineLogStream_DoesNotDuplicateTimestampsIfAlreadyPresent()
    {
        string? receivedLog = null;

        Action<string> handler = msg =>
        {
            if (msg.Contains("[IDE Connection] Connected to active IDE environment: VS Code"))
            {
                receivedLog = msg;
            }
        };
        EngineLogStream.OnLog += handler;

        try
        {
            string preTimestamped = "[20:55:00] [IDE Connection] Connected to active IDE environment: VS Code";
            EngineLogStream.Log(preTimestamped);

            Assert.NotNull(receivedLog);
            _output.WriteLine($"Logged Output: {receivedLog}");

            Assert.Equal(preTimestamped, receivedLog);
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }

    [Fact]
    public void TestEngineLogStream_FormatsDividerLinesWithTimestamp()
    {
        string? receivedLog = null;

        Action<string> handler = msg =>
        {
            if (msg.Contains("──────────────────────────────────────────────────────────────────────"))
            {
                receivedLog = msg;
            }
        };
        EngineLogStream.OnLog += handler;

        try
        {
            string divider = "──────────────────────────────────────────────────────────────────────";
            EngineLogStream.Log(divider);

            Assert.NotNull(receivedLog);
            _output.WriteLine($"Logged Output: {receivedLog}");

            var regex = new Regex(@"^\[\d{2}:\d{2}:\d{2}\] ──────────────────────────────────────────────────────────────────────$");
            Assert.Matches(regex, receivedLog);
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }

    [Fact]
    public void TestLiveLogConsole_SimulatesFullIdeAndMcpActivityStream()
    {
        List<string> capturedLogs = new();

        Action<string> handler = msg =>
        {
            if (msg.Contains("[Roslyn Scanner] Vulnerability SEC002") || 
                msg.Contains("[Security Veto] HARD VETO ENFORCED") ||
                msg.Contains("Executing get_tendency_profile"))
            {
                capturedLogs.Add(msg);
            }
        };
        EngineLogStream.OnLog += handler;

        _output.WriteLine("==========================================================================");
        _output.WriteLine("       LIVE ACTIVITY CONSOLE REAL-TIME STREAM SIMULATION TEST              ");
        _output.WriteLine("==========================================================================");

        try
        {
            EngineLogStream.Log("[Roslyn Scanner] Vulnerability SEC002 (SQL Injection) detected in UserRepository.cs:L14");
            EngineLogStream.Log("[Security Veto] HARD VETO ENFORCED: Rejected candidate patch due to CRITICAL SQL Injection");
            EngineLogStream.Log("[MCP Tool] Executing get_tendency_profile for scope 'default'");

            Assert.True(capturedLogs.Count >= 3, "Must capture simulated activity log entries");

            foreach (var logLine in capturedLogs)
            {
                _output.WriteLine(logLine);
                Assert.Matches(new Regex(@"^\[\d{2}:\d{2}:\d{2}\]"), logLine);
            }
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }

    [Fact]
    public void TestLiveLogConsole_SimulatesRichWorkspaceScanAndFileAnalysisLogs()
    {
        List<string> capturedLogs = new();

        Action<string> handler = msg =>
        {
            if (msg.Contains("[AST Code Quality] Workspace Scan:") || 
                msg.Contains("[Roslyn Security Audit]") ||
                msg.Contains("SEC002_SQL_INJECTION_RISK") ||
                msg.Contains("[MCP Context Compiler] Context ready"))
            {
                capturedLogs.Add(msg);
            }
        };
        EngineLogStream.OnLog += handler;

        _output.WriteLine("==========================================================================");
        _output.WriteLine("       RICH WORKSPACE QUALITY SCAN & FILE ANALYSIS SIMULATION TEST        ");
        _output.WriteLine("==========================================================================");

        try
        {
            // Initial scan simulation
            EngineLogStream.Log("[AST Code Quality] Workspace Scan: 24 C# source files found. Scanned sample LOC: 2,450.");
            EngineLogStream.Log("[Roslyn Security Audit] 0 vulnerabilities detected in sample. Hard Security Veto: ACTIVE.");
            EngineLogStream.Log("  ├─ [HIGH] SEC002_SQL_INJECTION_RISK L14: SQL query uses dynamic string concatenation instead of parameterized query.");
            EngineLogStream.Log("[MCP Context Compiler] Context ready for 'OrderService.cs' | Active Preferences: 3");

            Assert.True(capturedLogs.Count >= 4, "Must capture simulated workspace scan and analysis log entries");

            foreach (var logLine in capturedLogs)
            {
                _output.WriteLine(logLine);
                Assert.Matches(new Regex(@"^\[\d{2}:\d{2}:\d{2}\]"), logLine);
            }
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }

    [Fact]
    public void TestLiveLogConsole_SimulatesWorkspaceScanWithDetailedSecurityFindings()
    {
        List<string> capturedLogs = new();

        Action<string> handler = msg =>
        {
            if (msg.Contains("3609 C# source files found") ||
                msg.Contains("11 security finding(s) detected") ||
                msg.Contains("Auth.cs L6") ||
                msg.Contains("and 9 more findings"))
            {
                capturedLogs.Add(msg);
            }
        };
        EngineLogStream.OnLog += handler;

        _output.WriteLine("==========================================================================");
        _output.WriteLine("     WORKSPACE SCAN DETAILED SECURITY FINDINGS SIMULATION TEST            ");
        _output.WriteLine("==========================================================================");

        try
        {
            EngineLogStream.Log("[AST Code Quality] Workspace Scan: 3609 C# source files found. Scanned sample LOC: 4,105.");
            EngineLogStream.Log("[Roslyn Security Audit] 11 security finding(s) detected across sample. Hard Security Veto: ACTIVE.");
            EngineLogStream.Log("  ├─ [CRITICAL] Auth.cs L6: Potential hardcoded secret or API credential detected in code string literal.");
            EngineLogStream.Log("  └─ ... and 9 more findings across workspace.");

            Assert.True(capturedLogs.Count >= 4, "Must capture simulated detailed security findings");

            foreach (var logLine in capturedLogs)
            {
                _output.WriteLine(logLine);
                Assert.Matches(new Regex(@"^\[\d{2}:\d{2}:\d{2}\]"), logLine);
            }
        }
        finally
        {
            EngineLogStream.OnLog -= handler;
        }
    }
}
