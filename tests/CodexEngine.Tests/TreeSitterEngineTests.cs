using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

/// <summary>
/// Unit tests for 3-Layer Universal Tree-sitter Polyglot Engine.
/// </summary>
public class TreeSitterEngineTests
{
    [Fact]
    public void TestLayer1_2_3_PythonAnalysis()
    {
        var engine = new TreeSitterEngine();
        string pyCode = @"
@dataclass
class UserDto:
    name: str

async def process(user_input):
    secret_key = 'AKIAIOSFODNN7EXAMPLE'
    eval(user_input)
";

        var result = engine.Analyze("python", pyCode);
        Assert.Equal("python", result.Language);
        Assert.NotNull(result.AstRootNode);
        Assert.Contains(result.StylePatterns, p => p == "dataclass");
        Assert.Contains(result.StylePatterns, p => p == "async_await");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC004_INSECURE_EVAL");
    }

    [Fact]
    public void TestLayer1_2_3_TypeScriptAnalysis()
    {
        var engine = new TreeSitterEngine();
        string tsCode = @"
interface User { id: string; }

export async function getUser(id: string) {
    const sql = 'SELECT * FROM users WHERE id = ' + id;
    return await db.query(sql);
}
";

        var result = engine.Analyze("typescript", tsCode);
        Assert.Equal("typescript", result.Language);
        Assert.Contains(result.StylePatterns, p => p == "interface_vs_type");
        Assert.Contains(result.StylePatterns, p => p == "async_await");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION");
    }

    [Fact]
    public void TestLayer1_2_3_RustAnalysis()
    {
        var engine = new TreeSitterEngine();
        string rustCode = @"
#[tokio::main]
async fn main() {
    let apiKey = ""AKIAIOSFODNN7EXAMPLE"";
    unsafe {
        // memory operation
    }
}
";

        var result = engine.Analyze("rust", rustCode);
        Assert.Equal("rust", result.Language);
        Assert.Contains(result.StylePatterns, p => p == "tokio_async");
        Assert.Contains(result.StylePatterns, p => p == "unsafe_blocks");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC005_UNSAFE_BLOCK");
    }
}
