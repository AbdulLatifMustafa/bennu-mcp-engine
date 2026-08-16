using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace CodexEngine.Core;

/// <summary>
/// Automatically detects workspace folders currently open in Antigravity IDE, Cursor, VS Code,
/// and other AI IDEs by reading their local storage (workspaceStorage) without requiring manual config.
/// </summary>
public static class WorkspaceDetector
{
    // Known IDE storage locations relative to %APPDATA%
    private static readonly string[] IdeStorageRoots =
    [
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Antigravity", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Antigravity IDE", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Cursor", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Code", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VSCodium", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Windsurf", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Trae", "User", "workspaceStorage"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "devin", "User", "workspaceStorage"),
    ];

    /// <summary>
    /// Scans all known IDE workspace storage folders and returns consolidated active workspace paths.
    /// Filters out redundant subfolders and generic system folders (Desktop, User Profile).
    /// </summary>
    public static List<string> DetectActiveWorkspaces(double maxAgeHours = 168)
    {
        var rawPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cutoff = DateTime.UtcNow.AddHours(-maxAgeHours);

        foreach (var storageRoot in IdeStorageRoots)
        {
            if (!Directory.Exists(storageRoot))
                continue;

            try
            {
                foreach (var entry in Directory.GetDirectories(storageRoot))
                {
                    try
                    {
                        var dirInfo = new DirectoryInfo(entry);
                        if (dirInfo.LastWriteTimeUtc < cutoff)
                            continue;

                        string workspaceJsonPath = Path.Combine(entry, "workspace.json");
                        if (!File.Exists(workspaceJsonPath))
                            continue;

                        string? folderPath = ExtractFolderPath(workspaceJsonPath);
                        if (folderPath != null && Directory.Exists(folderPath))
                        {
                            rawPaths.Add(folderPath);

                            // Include parent if folder is a subfolder like 'src' or 'scr'
                            string folderName = Path.GetFileName(folderPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                            if (string.Equals(folderName, "src", StringComparison.OrdinalIgnoreCase) ||
                                string.Equals(folderName, "scr", StringComparison.OrdinalIgnoreCase))
                            {
                                var parent = Directory.GetParent(folderPath);
                                if (parent != null && parent.Exists)
                                    rawPaths.Add(parent.FullName);
                            }
                        }
                    }
                    catch
                    {
                        // Skip malformed entries
                    }
                }
            }
            catch
            {
                // Skip inaccessible storage roots
            }
        }

        return ConsolidateWorkspacePaths(rawPaths);
    }

    /// <summary>
    /// Scans all known IDE workspace storage folders and returns the single most recently modified workspace path.
    /// Returns null if no active workspaces are found.
    /// </summary>
    public static string? DetectMostRecentWorkspace()
    {
        var candidates = new List<(string Path, DateTime LastWrite)>();

        foreach (var storageRoot in IdeStorageRoots)
        {
            if (!Directory.Exists(storageRoot))
                continue;

            try
            {
                foreach (var entry in Directory.GetDirectories(storageRoot))
                {
                    try
                    {
                        string workspaceJsonPath = Path.Combine(entry, "workspace.json");
                        if (!File.Exists(workspaceJsonPath))
                            continue;

                        var dirInfo = new DirectoryInfo(entry);
                        string? folderPath = ExtractFolderPath(workspaceJsonPath);
                        if (folderPath != null && Directory.Exists(folderPath))
                        {
                            candidates.Add((folderPath, dirInfo.LastWriteTimeUtc));
                        }
                    }
                    catch (Exception ex) { EngineLogStream.Log($"[Workspace] Invalid workspace entry: {ex.Message}"); }
                }
            }
            catch (Exception ex) { EngineLogStream.Log($"[Workspace] Failed to read workspace file: {ex.Message}"); }
        }

        if (candidates.Count == 0)
            return null;

        var ordered = candidates.OrderByDescending(c => c.LastWrite).ToList();
        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop).TrimEnd('\\', '/');
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\', '/');

        foreach (var candidate in ordered)
        {
            string p = Path.GetFullPath(candidate.Path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!p.Equals(desktop, StringComparison.OrdinalIgnoreCase) &&
                !p.Equals(userProfile, StringComparison.OrdinalIgnoreCase))
            {
                return p;
            }
        }

        return null;
    }

    /// <summary>
    /// Consolidates raw paths by removing system roots (Desktop, User Profile) and eliminating subfolders
    /// whose parent projects are already included in the set.
    /// </summary>
    public static List<string> ConsolidateWorkspacePaths(IEnumerable<string> rawPaths)
    {
        var validPaths = rawPaths
            .Where(p => !string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
            .Select(p => Path.GetFullPath(p).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        string desktop = Environment.GetFolderPath(Environment.SpecialFolder.Desktop).TrimEnd('\\', '/');
        string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile).TrimEnd('\\', '/');

        // Filter out system root folders
        validPaths = validPaths.Where(p =>
            !p.Equals(desktop, StringComparison.OrdinalIgnoreCase) &&
            !p.Equals(userProfile, StringComparison.OrdinalIgnoreCase)).ToList();

        // Sort by length ascending (top-level folders first)
        validPaths.Sort((a, b) => a.Length.CompareTo(b.Length));

        var consolidated = new List<string>();
        foreach (var path in validPaths)
        {
            bool isSubfolder = consolidated.Any(parent =>
                path.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith(parent + "/", StringComparison.OrdinalIgnoreCase));

            if (!isSubfolder)
            {
                consolidated.Add(path);
            }
        }

        return consolidated;
    }

    private static string? ExtractFolderPath(string workspaceJsonPath)
    {
        try
        {
            string json = File.ReadAllText(workspaceJsonPath);
            using var doc = JsonDocument.Parse(json);

            if (doc.RootElement.TryGetProperty("folder", out var folderElem))
            {
                return DecodeFolderUri(folderElem.GetString());
            }

            if (doc.RootElement.TryGetProperty("workspace", out var workspaceElem))
            {
                string? decoded = DecodeFolderUri(workspaceElem.GetString());
                if (decoded != null)
                {
                    string? dir = Path.GetDirectoryName(decoded);
                    return dir != null && Directory.Exists(dir) ? dir : null;
                }
            }
        }
        catch
        {
            // Skip unreadable files
        }

        return null;
    }

    private static string? DecodeFolderUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
            return null;

        try
        {
            if (uri.StartsWith("file:///", StringComparison.OrdinalIgnoreCase))
            {
                string decoded = Uri.UnescapeDataString(uri["file:///".Length..]);
                decoded = decoded.Replace('/', Path.DirectorySeparatorChar);
                if (decoded.Length >= 2 && decoded[1] == ':')
                    decoded = char.ToUpper(decoded[0]) + decoded[1..];

                return Directory.Exists(decoded) ? decoded : null;
            }
        }
        catch
        {
            // Ignore malformed URIs
        }

        return null;
    }
}
