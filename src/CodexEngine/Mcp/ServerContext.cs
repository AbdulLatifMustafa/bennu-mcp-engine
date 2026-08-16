using ModelContextProtocol.Server;

namespace CodexEngine.Mcp;

/// <summary>
/// Singleton context holding reference to the active McpServer instance and supporting resource notification.
/// Design rationale: ServerContext singleton allows all layers to trigger resource push notifications over MCP.
/// </summary>
public class ServerContext
{
    private McpServer? _server;

    public McpServer? Server => _server;

    public void SetServer(McpServer server)
    {
        _server = server ?? throw new ArgumentNullException(nameof(server));
    }

    /// <summary>
    /// Notifies connected MCP clients that a resource has changed.
    /// </summary>
    public async Task NotifyResourceChangedAsync(string uri, CancellationToken cancellationToken = default)
    {
        if (_server != null)
        {
            try
            {
                await _server.SendNotificationAsync(
                    "notifications/resources/updated",
                    new { uri },
                    serializerOptions: null,
                    cancellationToken: cancellationToken
                ).ConfigureAwait(false);
            }
            catch
            {
                // Suppress transport/closed IO exceptions to prevent daemon crashes
            }
        }
    }
}
