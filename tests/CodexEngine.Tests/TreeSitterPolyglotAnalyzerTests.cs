using System.Linq;
using CodexEngine.Parser;
using Xunit;

namespace CodexEngine.Tests;

public class TreeSitterPolyglotAnalyzerTests
{
    private readonly TreeSitterPolyglotAnalyzer _analyzer = new();

    [Fact]
    public void Analyze_PythonCode_ExtractsStylePatternsAndSecurityFindings()
    {
        // Arrange
        string filePath = "service.py";
        string code = """
            from dataclasses import dataclass

            @dataclass
            class UserConfig:
                api_key: str = "AKIAIOSFODNN7EXAMPLE"
                db_password: str = "password=secret123"

            async def fetch_user_data(user_id: int) -> dict:
                code = "print('executing')"
                eval(code)
                exec(code)
                return {"id": user_id}
            """;

        // Act
        PolyglotResult result = _analyzer.Analyze(filePath, code);

        // Assert
        Assert.Equal("python", result.Language);
        Assert.Contains("type_hints", result.StylePatterns);
        Assert.Contains("dataclass", result.StylePatterns);
        Assert.Contains("async_def", result.StylePatterns);

        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC004_INSECURE_EVAL");
    }

    [Fact]
    public void Analyze_TypeScriptCode_ExtractsStylePatternsAndSecurityFindings()
    {
        // Arrange
        string filePath = "app.ts";
        string code = """
            interface User {
                id: number;
                name: string;
            }

            type UserRole = "admin" | "user";

            const secretToken = "bearer eyJhbGciOiJIUzI1NiI...";

            async function queryUser(name: string): Promise<User | null> {
                const user = await fetchUser(name);
                const query = "SELECT * FROM users WHERE name = " + name;
                return user?.name !== null ? user : null;
            }
            """;

        // Act
        PolyglotResult result = _analyzer.Analyze(filePath, code);

        // Assert
        Assert.Equal("typescript", result.Language);
        Assert.Contains("interface_vs_type", result.StylePatterns);
        Assert.Contains("async_await", result.StylePatterns);
        Assert.Contains("strict_nulls", result.StylePatterns);

        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION");
    }

    [Fact]
    public void Analyze_RustCode_ExtractsStylePatternsAndSecurityFindings()
    {
        // Arrange
        string filePath = "main.rs";
        string code = """
            #[derive(Debug, Clone)]
            pub struct ServerConfig {
                pub port: u16,
            }

            #[tokio::main]
            async fn main() {
                let secret_key = "password=super_secret_key";
                unsafe {
                    raw_pointer_op();
                }
            }
            """;

        // Act
        PolyglotResult result = _analyzer.Analyze(filePath, code);

        // Assert
        Assert.Equal("rust", result.Language);
        Assert.Contains("tokio_async", result.StylePatterns);
        Assert.Contains("derive_traits", result.StylePatterns);
        Assert.Contains("unsafe_blocks", result.StylePatterns);

        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
    }

    [Fact]
    public void Analyze_CSharpCode_DelegatesToRoslynCodeAnalyzer()
    {
        // Arrange
        string filePath = "Service.cs";
        string code = """
            namespace Demo;

            public record Person(string Name, int Age);

            public class DataService
            {
                private const string ApiSecret = "secret=123456789";

                public async Task ProcessAsync()
                {
                    await Task.Delay(10);
                }
            }
            """;

        // Act
        PolyglotResult result = _analyzer.Analyze(filePath, code);

        // Assert
        Assert.Equal("csharp", result.Language);
        Assert.Contains("prefers_record_types", result.StylePatterns);
        Assert.Contains("prefers_async_await", result.StylePatterns);
        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC001_HARDCODED_SECRET");
    }

    [Fact]
    public void Analyze_UnknownFileType_ReturnsUnknownLanguageAndEmptyResults()
    {
        // Arrange
        string filePath = "readme.txt";
        string code = "Just a text file with no code.";

        // Act
        PolyglotResult result = _analyzer.Analyze(filePath, code);

        // Assert
        Assert.Equal("unknown", result.Language);
        Assert.Empty(result.StylePatterns);
        Assert.Empty(result.SecurityFindings);
    }

    [Fact]
    public void TreeSitterNative_ManagedFallback_ParsesASTNodesCorrectly()
    {
        // Arrange
        string code = "def hello(): pass";

        // Act
        TreeSitterNode root = TreeSitterNative.ParseManaged("python", code);

        // Assert
        Assert.NotNull(root);
        Assert.Equal("module", root.Type);
        Assert.NotEmpty(root.Children);
    }
}
