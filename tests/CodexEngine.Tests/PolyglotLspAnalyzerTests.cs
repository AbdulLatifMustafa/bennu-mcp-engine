using System.Threading.Tasks;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for Polyglot LSP stdio client and semantic token parser.
/// </summary>
public class PolyglotLspAnalyzerTests
{
    [Fact]
    public async Task TestPythonLspSemanticTokenAnalysis()
    {
        var analyzer = new PolyglotLspAnalyzer();
        string pyCode = @"
@dataclass
class UserDto:
    name: str

async def fetch_user(user_id):
    secret = 'AKIAIOSFODNN7EXAMPLEkey123'
    eval(user_id)
";

        var result = await analyzer.AnalyzeAsync("app.py", pyCode);
        Assert.Equal("python", result.Language);
        Assert.Contains(result.StylePatterns, p => p == "dataclass");
        Assert.Contains(result.StylePatterns, p => p == "async_await");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC004_INSECURE_EVAL");
    }

    [Fact]
    public async Task TestTypeScriptLspSemanticTokenAnalysis()
    {
        var analyzer = new PolyglotLspAnalyzer();
        string tsCode = @"
interface UserProfile {
    id: string;
}

export async function getUser(id: string) {
    const sql = 'SELECT * FROM users WHERE id = ' + id;
    return await db.query(sql);
}
";

        var result = await analyzer.AnalyzeAsync("user.ts", tsCode);
        Assert.Equal("typescript", result.Language);
        Assert.Contains(result.StylePatterns, p => p == "interface_vs_type");
        Assert.Contains(result.StylePatterns, p => p == "async_await");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION");
    }
}
