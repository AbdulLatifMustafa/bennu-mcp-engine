using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace CodexEngine.Core;

/// <summary>
/// Discovers and automatically injects Bennu MCP server configurations into all major IDEs
/// and AI coding assistants currently on the market:
/// Google Antigravity, Claude Desktop, Cursor, VS Code, Windsurf, Roo Code, Cline, Zed, Continue.dev, JetBrains.
/// </summary>
public static class IdeConfigurator
{
    public record SetupResult(string IdeName, string ConfigPath, bool Success, string Message);

    /// <summary>
    /// Configures all detected IDEs on the market with the Bennu executable.
    /// </summary>
    public static List<SetupResult> SetupAll(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        var results = new List<SetupResult>
        {
            SetupAntigravity(exePath, workspacePath),
            SetupClaudeDesktop(exePath, workspacePath),
            SetupCursor(exePath, workspacePath),
            SetupVsCode(exePath, workspacePath),
            SetupWindsurf(exePath, workspacePath),
            SetupRooCode(exePath, workspacePath),
            SetupCline(exePath, workspacePath),
            SetupZed(exePath, workspacePath),
            SetupContinue(exePath, workspacePath),
            SetupJetBrains(exePath, workspacePath)
        };
        return results;
    }

    /// <summary>
    /// Configures Google Antigravity (AGY) global and workspace MCP configurations.
    /// </summary>
    public static SetupResult SetupAntigravity(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string configPath = Path.Combine(userProfile, ".gemini", "antigravity", "mcp_config.json");

        var res = UpdateMcpConfigFile("Google Antigravity", configPath, "mcpServers", "bennu", exePath, workspacePath);

        // Also write workspace-level .gemini/mcp.json if workspacePath exists
        if (!string.IsNullOrWhiteSpace(workspacePath) && Directory.Exists(workspacePath))
        {
            string wsConfig = Path.Combine(workspacePath, ".gemini", "mcp.json");
            UpdateMcpConfigFile("Google Antigravity (Workspace)", wsConfig, "mcpServers", "bennu", exePath, workspacePath);
        }

        return res;
    }

    /// <summary>
    /// Configures Claude Desktop.
    /// </summary>
    public static SetupResult SetupClaudeDesktop(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string configPath = Path.Combine(appData, "Claude", "claude_desktop_config.json");

        return UpdateMcpConfigFile("Claude Desktop", configPath, "mcpServers", "bennu", exePath, workspacePath);
    }

    /// <summary>
    /// Configures Cursor editor (global & workspace).
    /// </summary>
    public static SetupResult SetupCursor(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string configPath = Path.Combine(userProfile, ".cursor", "mcp.json");

        var res = UpdateMcpConfigFile("Cursor", configPath, "mcpServers", "bennu", exePath, workspacePath);

        if (!string.IsNullOrWhiteSpace(workspacePath) && Directory.Exists(workspacePath))
        {
            string wsConfig = Path.Combine(workspacePath, ".cursor", "mcp.json");
            UpdateMcpConfigFile("Cursor (Workspace)", wsConfig, "mcpServers", "bennu", exePath, workspacePath);
        }

        return res;
    }

    /// <summary>
    /// Configures VS Code (.vscode/mcp.json).
    /// </summary>
    public static SetupResult SetupVsCode(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string targetDir = !string.IsNullOrWhiteSpace(workspacePath) && Directory.Exists(workspacePath)
            ? workspacePath
            : Directory.GetCurrentDirectory();
        
        string configPath = Path.Combine(targetDir, ".vscode", "mcp.json");
        return UpdateMcpConfigFile("VS Code", configPath, "servers", "bennu", exePath, targetDir);
    }

    /// <summary>
    /// Configures Windsurf by Codeium.
    /// </summary>
    public static SetupResult SetupWindsurf(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string configPath = Path.Combine(userProfile, ".codeium", "windsurf", "mcp_config.json");

        return UpdateMcpConfigFile("Windsurf", configPath, "mcpServers", "bennu", exePath, workspacePath);
    }

    /// <summary>
    /// Configures Roo Code (Roo Cline extension for VS Code).
    /// </summary>
    public static SetupResult SetupRooCode(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string configPath = Path.Combine(appData, "Code", "User", "globalStorage", "rooveterinaryinc.roo-cline", "settings", "cline_mcp_settings.json");

        return UpdateMcpConfigFile("Roo Code", configPath, "mcpServers", "bennu", exePath, workspacePath);
    }

    /// <summary>
    /// Configures Cline (Claude Dev extension for VS Code).
    /// </summary>
    public static SetupResult SetupCline(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string configPath = Path.Combine(appData, "Code", "User", "globalStorage", "saoudrizwan.claude-dev", "settings", "cline_mcp_settings.json");

        return UpdateMcpConfigFile("Cline", configPath, "mcpServers", "bennu", exePath, workspacePath);
    }

    /// <summary>
    /// Configures Zed editor.
    /// </summary>
    public static SetupResult SetupZed(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string configPath = Path.Combine(appData, "Zed", "settings.json");

        try
        {
            string? dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            JsonObject rootNode = LoadOrCreateJson(configPath);

            if (!rootNode.ContainsKey("context_servers") || rootNode["context_servers"] is not JsonObject)
            {
                rootNode["context_servers"] = new JsonObject();
            }

            var serversObj = rootNode["context_servers"]!.AsObject();
            serversObj["bennu"] = new JsonObject
            {
                ["command"] = exePath,
                ["args"] = new JsonArray { "--stdio" }
            };

            SaveJson(configPath, rootNode);
            return new SetupResult("Zed", configPath, true, $"Successfully configured 'bennu' context server in {configPath}");
        }
        catch (Exception ex)
        {
            return new SetupResult("Zed", configPath, false, $"Failed to configure Zed: {ex.Message}");
        }
    }

    /// <summary>
    /// Configures Continue.dev.
    /// </summary>
    public static SetupResult SetupContinue(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        string configPath = Path.Combine(userProfile, ".continue", "config.json");

        try
        {
            string? dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            JsonObject rootNode = LoadOrCreateJson(configPath);

            if (!rootNode.ContainsKey("experimental") || rootNode["experimental"] is not JsonObject)
            {
                rootNode["experimental"] = new JsonObject();
            }

            var expObj = rootNode["experimental"]!.AsObject();
            if (!expObj.ContainsKey("modelContextProtocolServers") || expObj["modelContextProtocolServers"] is not JsonArray)
            {
                expObj["modelContextProtocolServers"] = new JsonArray();
            }

            var mcpArray = expObj["modelContextProtocolServers"]!.AsArray();
            
            // Remove existing entry for bennu if exists
            for (int i = mcpArray.Count - 1; i >= 0; i--)
            {
                if (mcpArray[i] is JsonObject item && item.TryGetPropertyValue("name", out var n) && n?.ToString() == "bennu")
                {
                    mcpArray.RemoveAt(i);
                }
            }

            var bennuEntry = new JsonObject
            {
                ["name"] = "bennu",
                ["command"] = exePath,
                ["args"] = new JsonArray { "--stdio" }
            };
            mcpArray.Add(bennuEntry);

            SaveJson(configPath, rootNode);
            return new SetupResult("Continue.dev", configPath, true, $"Successfully configured 'bennu' MCP server in {configPath}");
        }
        catch (Exception ex)
        {
            return new SetupResult("Continue.dev", configPath, false, $"Failed to configure Continue.dev: {ex.Message}");
        }
    }

    /// <summary>
    /// Configures JetBrains IDEs (IntelliJ, PyCharm, Rider, WebStorm).
    /// </summary>
    public static SetupResult SetupJetBrains(string? customExePath = null, string? workspacePath = null)
    {
        string exePath = ResolveExecutablePath(customExePath);
        string targetDir = !string.IsNullOrWhiteSpace(workspacePath) && Directory.Exists(workspacePath)
            ? workspacePath
            : Directory.GetCurrentDirectory();

        string configPath = Path.Combine(targetDir, ".idea", "mcp.json");
        return UpdateMcpConfigFile("JetBrains IDEs", configPath, "mcpServers", "bennu", exePath, targetDir);
    }

    private static SetupResult UpdateMcpConfigFile(
        string ideName,
        string configPath,
        string rootKey,
        string serverName,
        string exePath,
        string? workspacePath)
    {
        try
        {
            string? dir = Path.GetDirectoryName(configPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            JsonObject rootNode = LoadOrCreateJson(configPath);

            if (!rootNode.ContainsKey(rootKey) || rootNode[rootKey] is not JsonObject)
            {
                rootNode[rootKey] = new JsonObject();
            }

            var serversObj = rootNode[rootKey]!.AsObject();

            var serverConfig = new JsonObject
            {
                ["command"] = exePath,
                ["args"] = new JsonArray { "--stdio" }
            };

            if (!string.IsNullOrWhiteSpace(workspacePath))
            {
                serverConfig["env"] = new JsonObject
                {
                    ["CODEX_PROJECT_PATH"] = workspacePath
                };
            }

            serversObj[serverName] = serverConfig;
            SaveJson(configPath, rootNode);

            return new SetupResult(ideName, configPath, true, $"Successfully configured '{serverName}' in {configPath}");
        }
        catch (Exception ex)
        {
            return new SetupResult(ideName, configPath, false, $"Failed to configure {ideName}: {ex.Message}");
        }
    }

    private static JsonObject LoadOrCreateJson(string path)
    {
        if (File.Exists(path))
        {
            try
            {
                string existingJson = File.ReadAllText(path);
                return JsonNode.Parse(existingJson)?.AsObject() ?? new JsonObject();
            }
            catch
            {
                return new JsonObject();
            }
        }
        return new JsonObject();
    }

    private static void SaveJson(string path, JsonObject rootNode)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };
        string updatedJson = rootNode.ToJsonString(options);
        File.WriteAllText(path, updatedJson);
    }

    private static string ResolveExecutablePath(string? customExePath)
    {
        if (!string.IsNullOrWhiteSpace(customExePath) && File.Exists(customExePath))
        {
            return Path.GetFullPath(customExePath);
        }

        string baseDir = AppContext.BaseDirectory;
        string exeCandidate = Path.Combine(baseDir, "Bennu.exe");
        if (File.Exists(exeCandidate))
        {
            return exeCandidate;
        }

        string currentProc = Environment.ProcessPath ?? string.Empty;
        if (!string.IsNullOrWhiteSpace(currentProc) && File.Exists(currentProc))
        {
            return currentProc;
        }

        return "Bennu.exe";
    }
}
