using System;
using System.IO;
using System.Linq;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Comprehensive polyglot security and multi-language real environment test suite.
/// Validates static code analysis and security finding detection across C#, Python, TypeScript/JavaScript, and Rust.
/// </summary>
public class PolyglotSecurityIntegrationTests
{
    [Fact]
    public void TestCSharpSecurityFindings_HardcodedSecretAndSqlInjectionAndWeakCrypto()
    {
        var analyzer = new TreeSitterPolyglotAnalyzer();
        string csharpCode = @"
using System;
using System.Data.SqlClient;
using System.Security.Cryptography;

public class SecurityTest
{
    private string apiKey = ""AKIAIOSFODNN7EXAMPLEkey123"";

    public void ExecuteUserQuery(string userInput)
    {
        string sql = ""SELECT * FROM Users WHERE Username = '"" + userInput + ""'"";
        var cmd = new SqlCommand(sql);

        using var md5 = MD5.Create();
    }
}";

        var result = analyzer.Analyze("SecurityTest.cs", csharpCode);

        Assert.Equal("csharp", result.Language);
        Assert.True(result.SecurityFindings.Count >= 3, $"Expected at least 3 security findings, found {result.SecurityFindings.Count}");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION_RISK");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC003_WEAK_CRYPTO");
    }

    [Fact]
    public void TestPythonSecurityFindings_HardcodedSecretAndInsecureEval()
    {
        var analyzer = new TreeSitterPolyglotAnalyzer();
        string pythonCode = @"
import os

API_TOKEN = ""password=super_secret_token_here""

def process_user_input(user_formula):
    result = eval(user_formula)
    return result

@dataclass
class UserDto:
    name: str
    age: int
";

        var result = analyzer.Analyze("app.py", pythonCode);

        Assert.Equal("python", result.Language);
        Assert.True(result.SecurityFindings.Count >= 2, $"Expected at least 2 security findings in Python, found {result.SecurityFindings.Count}");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC004_INSECURE_EVAL");
        Assert.Contains(result.StylePatterns, p => p == "dataclass");
        Assert.Contains(result.StylePatterns, p => p == "type_hints");
    }

    [Fact]
    public void TestTypeScriptSecurityFindings_SqlInjectionAndHardcodedToken()
    {
        var analyzer = new TreeSitterPolyglotAnalyzer();
        string tsCode = @"
import { db } from './db';

const jwtSecretToken = ""bearer eyJhbGciOiJIUzI1NiIsInR5cCI6IkpXVCJ9.eyJzdWIiOiIxMjM0NTY3ODkwIn0"";

export async function getUserData(userId: string): Promise<any> {
    const query = ""SELECT * FROM accounts WHERE id = '"" + userId + ""'"";
    const result = await db.query(query);
    return result?.data ?? null;
}

interface UserProfile {
    id: string;
    email: string;
}
";

        var result = analyzer.Analyze("userService.ts", tsCode);

        Assert.Equal("typescript", result.Language);
        Assert.True(result.SecurityFindings.Count >= 2, $"Expected at least 2 security findings in TypeScript, found {result.SecurityFindings.Count}");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION");
        Assert.Contains(result.StylePatterns, p => p == "interface_vs_type");
        Assert.Contains(result.StylePatterns, p => p == "async_await");
        Assert.Contains(result.StylePatterns, p => p == "strict_nulls");
    }

    [Fact]
    public void TestRustSecurityFindings_UnsafeBlockAndHardcodedSecret()
    {
        var analyzer = new TreeSitterPolyglotAnalyzer();
        string rustCode = @"
use tokio;

        const DB_PASS: &str = ""password=root123"";

#[derive(Debug, Clone)]
pub struct AppConfig {
    pub port: u16,
}

#[tokio::main]
async fn main() {
    unsafe {
        let raw_ptr: *mut i32 = std::ptr::null_mut();
        // Unsafe memory operation
    }
}
";

        var result = analyzer.Analyze("main.rs", rustCode);

        Assert.Equal("rust", result.Language);
        Assert.True(result.SecurityFindings.Count >= 1, $"Expected at least 1 security finding in Rust, found {result.SecurityFindings.Count}");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.StylePatterns, p => p == "tokio_async");
        Assert.Contains(result.StylePatterns, p => p == "derive_traits");
        Assert.Contains(result.StylePatterns, p => p == "unsafe_blocks");
    }

    [Fact]
    public void TestRealIdeEnvironmentPolyglotStruggleAndPreCommitInspection()
    {
        string tempPath = Path.Combine(Path.GetTempPath(), "CodexPolyglotTest_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempPath);

        try
        {
            var config = new CodexConfig { ProjectPath = tempPath };
            var database = new Database(Path.Combine(tempPath, "codex.db"));
            var writeBatcher = new WriteBatcher(database);
            var store = new TendencyStore(writeBatcher);
            var sentinel = new DebuggingSentinel(config);
            var snapshotManager = new SnapshotManager(config, store, sentinel);

            string devScope = CodexConfig.ResolveDeveloperScope(tempPath, config);

            // 1. Record strong preferences in baseline
            for (int i = 0; i < 25; i++)
            {
                store.Observe(devScope, "prefers_record_types", accepted: true);
                store.Observe(devScope, "prefers_async_await", accepted: true);
            }

            // 2. Simulate multi-language file editing and security auditing
            var analyzer = new TreeSitterPolyglotAnalyzer();

            var pyResult = analyzer.Analyze("api/auth.py", "secret_key = 'AKIAIOSFODNN7EXAMPLE'\ndef login(user):\n    eval(user)");
            var tsResult = analyzer.Analyze("src/client.ts", "const sql = 'SELECT * FROM users WHERE id=' + id;");
            var csResult = analyzer.Analyze("Services/Auth.cs", "public class AuthService { string key = \"password=secret123\"; }");

            Assert.True(pyResult.SecurityFindings.Count > 0);
            Assert.True(tsResult.SecurityFindings.Count > 0);
            Assert.True(csResult.SecurityFindings.Count > 0);

            // 3. Verify SessionSnapshot includes multi-language struggle & tendency context
            sentinel.RecordFileAccess(Path.Combine(tempPath, "api/auth.py"));
            sentinel.RecordFileAccess(Path.Combine(tempPath, "src/client.ts"));
            sentinel.RecordFileAccess(Path.Combine(tempPath, "Services/Auth.cs"));
            sentinel.RecordFileAccess(Path.Combine(tempPath, "docs/API.md")); // DocsWikiVisits

            var snapshot = snapshotManager.CreateSnapshot();
            Assert.NotNull(snapshot);
            Assert.Equal(devScope, snapshot.DeveloperScope);
            Assert.Contains(snapshot.ActiveStruggles, s => s.Contains("DocsWikiVisits"));

            // 4. Verify MCP Tools Integration
            var tools = new CodexMcpTools(store, new MarkovBehavior(writeBatcher), snapshotManager, config);
            var briefing = tools.GetProjectBriefing();
            Assert.NotNull(briefing);
            Assert.Equal(devScope, briefing.DeveloperScope);
        }
        finally
        {
            try { Directory.Delete(tempPath, true); } catch { }
        }
    }
}
