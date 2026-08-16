using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CodexEngine.Core.CognitiveState;

namespace CodexEngine.Core;

/// <summary>
/// Side-effect coordinator executing planned actions, managing backups, and executing rollbacks.
/// Provides process isolation and strict execution timeouts (15 seconds).
/// </summary>
public class ActionExecutionEngine
{
    private readonly string _backupDirectory;

    public ActionExecutionEngine(string? backupDirectory = null)
    {
        _backupDirectory = backupDirectory ?? Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory,
            "backups");

        try
        {
            if (!Directory.Exists(_backupDirectory))
                Directory.CreateDirectory(_backupDirectory);
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"ActionExecutionEngine constructor backup directory creation failed: {ex.Message}");
        }
    }

    /// <summary>
    /// Executes a planned action, handles preconditions, backups, and rollbacks on failure.
    /// </summary>
    public async Task<ActionOutcome> ExecuteAsync(ExecutableAction action, CancellationToken cancellationToken)
    {
        if (action == null)
            throw new ArgumentNullException(nameof(action));

        var sw = Stopwatch.StartNew();

        try
        {
            switch (action.ActionType.ToUpperInvariant())
            {
                case "WRITEFILE":
                    return await ExecuteWriteFileAsync(action, sw, cancellationToken).ConfigureAwait(false);

                case "BUILD":
                    return await ExecuteBuildAsync(action, sw, cancellationToken).ConfigureAwait(false);

                case "RUNTESTS":
                    return await ExecuteRunTestsAsync(action, sw, cancellationToken).ConfigureAwait(false);

                default:
                    return new ActionOutcome(action.ActionId, false, $"Unsupported action type: {action.ActionType}", sw.ElapsedMilliseconds, DateTime.UtcNow);
            }
        }
        catch (Exception ex)
        {
            return new ActionOutcome(action.ActionId, false, $"Execution crashed: {ex.Message}", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
    }

    private async Task<ActionOutcome> ExecuteWriteFileAsync(ExecutableAction action, Stopwatch sw, CancellationToken ct)
    {
        // 1. Precondition Check
        if (string.IsNullOrWhiteSpace(action.TargetPath))
            return new ActionOutcome(action.ActionId, false, "Target path is empty", sw.ElapsedMilliseconds, DateTime.UtcNow);

        string targetDir = Path.GetDirectoryName(action.TargetPath) ?? string.Empty;
        if (!string.IsNullOrEmpty(targetDir) && !Directory.Exists(targetDir))
        {
            try { Directory.CreateDirectory(targetDir); }
            catch (Exception ex) { return new ActionOutcome(action.ActionId, false, $"Failed to create directory: {ex.Message}", sw.ElapsedMilliseconds, DateTime.UtcNow); }
        }

        string backupPath = Path.Combine(_backupDirectory, $"{action.ActionId}_{Path.GetFileName(action.TargetPath)}.bak");
        bool fileExisted = File.Exists(action.TargetPath);

        // 2. Backup / Snapshot
        if (fileExisted)
        {
            try
            {
                File.Copy(action.TargetPath, backupPath, true);
            }
            catch (Exception ex)
            {
                return new ActionOutcome(action.ActionId, false, $"Backup failed: {ex.Message}", sw.ElapsedMilliseconds, DateTime.UtcNow);
            }
        }

        try
        {
            // 3. Execute
            await File.WriteAllTextAsync(action.TargetPath, action.PayloadJson, ct).ConfigureAwait(false);
            return new ActionOutcome(action.ActionId, true, "File written successfully", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            // 4. Rollback
            if (fileExisted && File.Exists(backupPath))
            {
                try { File.Copy(backupPath, action.TargetPath, true); }
                catch (Exception rollbackEx) { EngineLogStream.Log($"ActionExecutionEngine rollback restore failed: {rollbackEx.Message}"); }
            }
            else if (!fileExisted && File.Exists(action.TargetPath))
            {
                try { File.Delete(action.TargetPath); }
                catch (Exception rollbackEx) { EngineLogStream.Log($"ActionExecutionEngine rollback delete failed: {rollbackEx.Message}"); }
            }

            return new ActionOutcome(action.ActionId, false, $"Execution failed: {ex.Message}. Rollback executed.", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
    }

    private async Task<ActionOutcome> ExecuteBuildAsync(ExecutableAction action, Stopwatch sw, CancellationToken ct)
    {
        // 1. Precondition Check
        string workingDir = action.TargetPath;
        if (string.IsNullOrWhiteSpace(workingDir) || !Directory.Exists(workingDir))
            workingDir = Directory.GetCurrentDirectory();

        // 2. Execute process (dotnet build) with 15s timeout
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(15));

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "build --no-restore",
                WorkingDirectory = workingDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(startInfo);
            if (proc == null)
                return new ActionOutcome(action.ActionId, false, "Failed to start dotnet build process", sw.ElapsedMilliseconds, DateTime.UtcNow);

            var readOutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
            var readErrTask = proc.StandardError.ReadToEndAsync(cts.Token);
            var procTask = proc.WaitForExitAsync(cts.Token);

            if (await Task.WhenAny(procTask, Task.Delay(TimeSpan.FromSeconds(15), cts.Token)).ConfigureAwait(false) != procTask)
            {
                proc.Kill(true);
                return new ActionOutcome(action.ActionId, false, "Build timed out after 15 seconds", sw.ElapsedMilliseconds, DateTime.UtcNow);
            }

            string stdout = await readOutTask.ConfigureAwait(false);
            string stderr = await readErrTask.ConfigureAwait(false);
            bool success = proc.ExitCode == 0;

            string output = success ? "Build succeeded." : $"{stdout}\n{stderr}";
            return new ActionOutcome(action.ActionId, success, output, sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (OperationCanceledException)
        {
            return new ActionOutcome(action.ActionId, false, "Build process execution timed out or was cancelled", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            return new ActionOutcome(action.ActionId, false, $"Build crashed: {ex.Message}", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
    }

    private async Task<ActionOutcome> ExecuteRunTestsAsync(ExecutableAction action, Stopwatch sw, CancellationToken ct)
    {
        string workingDir = action.TargetPath;
        if (string.IsNullOrWhiteSpace(workingDir) || !Directory.Exists(workingDir))
            workingDir = Directory.GetCurrentDirectory();

        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(20)); // Tests get 20 seconds timeout

        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "dotnet",
                Arguments = "test --no-build",
                WorkingDirectory = workingDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            using var proc = Process.Start(startInfo);
            if (proc == null)
                return new ActionOutcome(action.ActionId, false, "Failed to start dotnet test process", sw.ElapsedMilliseconds, DateTime.UtcNow);

            var readOutTask = proc.StandardOutput.ReadToEndAsync(cts.Token);
            var readErrTask = proc.StandardError.ReadToEndAsync(cts.Token);
            var procTask = proc.WaitForExitAsync(cts.Token);

            if (await Task.WhenAny(procTask, Task.Delay(TimeSpan.FromSeconds(20), cts.Token)).ConfigureAwait(false) != procTask)
            {
                proc.Kill(true);
                return new ActionOutcome(action.ActionId, false, "Tests timed out after 20 seconds", sw.ElapsedMilliseconds, DateTime.UtcNow);
            }

            string stdout = await readOutTask.ConfigureAwait(false);
            string stderr = await readErrTask.ConfigureAwait(false);
            bool success = proc.ExitCode == 0;

            string output = success ? "All tests passed." : $"{stdout}\n{stderr}";
            return new ActionOutcome(action.ActionId, success, output, sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (OperationCanceledException)
        {
            return new ActionOutcome(action.ActionId, false, "Test process execution timed out or was cancelled", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
        catch (Exception ex)
        {
            return new ActionOutcome(action.ActionId, false, $"Tests crashed: {ex.Message}", sw.ElapsedMilliseconds, DateTime.UtcNow);
        }
    }
}
