using Xunit;
using CodexEngine.Parser;

namespace CodexEngine.Tests;

public class RoslynCodeAnalyzerTests
{
    private readonly RoslynCodeAnalyzer _analyzer = new();

    [Fact]
    public void AnalyzeCode_ExtractsStylePatterns_AsyncAndRecordAndPatternMatching()
    {
        string code = """
            using System.Threading.Tasks;
            
            public record UserDto(string Name, int Age);

            public class UserService
            {
                public async Task<string> GetStatusAsync(object input)
                {
                    await Task.Delay(1);
                    return input switch
                    {
                        int i => $"Integer: {i}",
                        string s => $"String: {s}",
                        _ => "Unknown"
                    };
                }
            }
            """;

        var result = _analyzer.AnalyzeCode(code);

        Assert.Contains("prefers_async_await", result.StylePatterns);
        Assert.Contains("prefers_record_types", result.StylePatterns);
        Assert.Contains("prefers_pattern_matching", result.StylePatterns);
    }

    [Fact]
    public void AnalyzeCode_DetectsHardcodedSecret_SecurityRuleSEC001()
    {
        string code = """
            public class Config
            {
                private const string ApiKey = "AKIAIOSFODNN7EXAMPLE_KEY";
            }
            """;

        var result = _analyzer.AnalyzeCode(code);

        Assert.Single(result.SecurityFindings);
        Assert.Equal("SEC001_HARDCODED_SECRET", result.SecurityFindings[0].RuleId);
        Assert.Equal("CRITICAL", result.SecurityFindings[0].Severity);
    }

    [Fact]
    public void AnalyzeCode_DetectsSqlInjectionRisk_SecurityRuleSEC002()
    {
        string code = """
            public class Repository
            {
                public void QueryUser(string inputName)
                {
                    string sql = "SELECT * FROM Users WHERE Name = '" + inputName + "'";
                    ExecuteSqlCommand(sql);
                }

                private void ExecuteSqlCommand(string sql) { }
            }
            """;

        var result = _analyzer.AnalyzeCode(code);

        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC002_SQL_INJECTION_RISK");
    }

    [Fact]
    public void AnalyzeCode_DetectsWeakCryptoAlgorithm_SecurityRuleSEC003()
    {
        string code = """
            using System.Security.Cryptography;

            public class CryptoHelper
            {
                public void HashData()
                {
                    var md5 = MD5.Create();
                }
            }
            """;

        var result = _analyzer.AnalyzeCode(code);

        Assert.Contains(result.SecurityFindings, f => f.RuleId == "SEC003_WEAK_CRYPTO");
    }
}
