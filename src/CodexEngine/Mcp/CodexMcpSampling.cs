using System.ComponentModel;
using CodexEngine.Sentinel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace CodexEngine.Mcp;

/// <summary>
/// Tool leveraging MCP Sampling to borrow connected LLM intelligence for analyzing rejection patterns.
/// Rule 3: Zero internet - complex inference is borrowed via MCP Sampling from the connected AI.
/// Design rationale: MCP Sampling borrows the connected client LLM's intelligence to summarize rejection patterns without external API calls.
/// </summary>
[McpServerToolType]
public class CodexMcpSampling
{
    private readonly ServerContext _serverContext;
    private readonly DebuggingSentinel _sentinel;

    public CodexMcpSampling(ServerContext serverContext, DebuggingSentinel sentinel)
    {
        _serverContext = serverContext ?? throw new ArgumentNullException(nameof(serverContext));
        _sentinel = sentinel ?? throw new ArgumentNullException(nameof(sentinel));
    }

    [McpServerTool(Name = "analyze_rejection_pattern")]
    [Description("Analyzes recent edit rejections and struggle patterns by sampling the connected client LLM (requires an active MCP Sampling host like Claude Desktop or Cursor).")]
    public async Task<string> AnalyzeRejectionPattern(
        [Description("Optional file path to focus analysis on")] string? filePath = null,
        CancellationToken cancellationToken = default)
    {
        var struggles = _sentinel.GetStruggles();
        if (filePath != null)
        {
            struggles = struggles.Where(s => s.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (struggles.Count == 0)
        {
            return "No recent rejection or struggle patterns recorded for analysis.";
        }

        string struggleSummary = string.Join("\n", struggles.Select(s => $"- [{s.Timestamp:HH:mm:ss}] {s.FilePath}: {s.Reason}"));

        if (_serverContext.Server == null)
        {
            return $"Recorded Struggle Signals:\n{struggleSummary}\n(MCP Sampling unavailable: ServerContext has no active server instance)";
        }

        try
        {
            var requestParams = new CreateMessageRequestParams
            {
                SystemPrompt = "You are a senior software architect analyzing code modification rejection patterns and struggle signals.",
                MaxTokens = 500,
                Messages = new List<SamplingMessage>
                {
                    new SamplingMessage
                    {
                        Role = Role.User,
                        Content = new List<ContentBlock>
                        {
                            new TextContentBlock
                            {
                                Text = $"""
                                    Please analyze the following developer struggle/rejection signals and explain the potential root causes:

                                    [Struggle Log]
                                    {struggleSummary}

                                    Focus strictly on identifying structural or pattern issues without hallucinating code fixes.
                                    """
                            }
                        }
                    }
                }
            };

            var result = await _serverContext.Server.SampleAsync(requestParams, cancellationToken).ConfigureAwait(false);
            if (result?.Content != null && result.Content.Count > 0)
            {
                var textBlocks = result.Content.OfType<TextContentBlock>().Select(t => t.Text);
                return string.Join("\n", textBlocks);
            }

            return $"Struggle Log:\n{struggleSummary}\n(Sampling completed with empty output)";
        }
        catch (Exception ex)
        {
            return $"Struggle Log:\n{struggleSummary}\n(MCP Sampling error: {ex.Message})";
        }
    }
}
