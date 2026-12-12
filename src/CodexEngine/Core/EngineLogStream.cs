using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

namespace CodexEngine.Core;

/// <summary>
/// Cross-process live log bridge.
///
/// DESIGN:
///   ALL processes (GUI + MCP) write every log line to the shared file:
///     %LOCALAPPDATA%\CodexEngine\live_stream.log
///
///   GUI process  → fires OnLog immediately (zero latency) AND writes PID-tagged line to file
///   MCP process  → writes plain (untagged) line to file; GUI tail picks it up
///
///   GUI tail skips lines tagged with its own PID to prevent duplication.
///
/// WHY THIS FIXES THE RACE:
///   Previously IsGuiProcess was set in the Loaded event (after window shows),
///   but FileWatcher starts 100ms after window construction — before Loaded.
///   With this design, ALL processes ALWAYS write to the shared file, so nothing
///   is lost regardless of timing.
/// </summary>
public static class EngineLogStream
{
    public enum LogLevel { Debug, Info, Warn, Error }
    public static LogLevel MinLevel { get; set; } = LogLevel.Info;
    // Log folder sits beside the running EXE so both GUI and MCP daemon
    // (launched from the same installation) always write to the same place.
    private static readonly string SharedLogDir = Path.Combine(
        AppDomain.CurrentDomain.BaseDirectory,
        "Log");

    public static readonly string LogFilePath = Path.Combine(SharedLogDir, "live_stream.log");

    // Tag embedded in every line written by the GUI so the tail can skip its own output
    private static readonly string GuiPidTag = $"[PID:{Environment.ProcessId}]";

    /// <summary>Fired in the GUI process for every log line (local + from MCP processes).</summary>
    public static event Action<string>? OnLog;

    /// <summary>True only in the visible GUI window process.</summary>
    public static bool IsGuiProcess { get; set; }

    private static long _lastReadPosition;
    private static FileSystemWatcher? _watcher;
    private static readonly object _fileLock = new();
    private static bool _tailStarted;

    // ─────────────────────────────────────────────────────────────────────────
    // PUBLIC API
    // ─────────────────────────────────────────────────────────────────────────

    private static readonly System.Text.RegularExpressions.Regex TimestampPrefixRegex =
        new(@"^\[\d{2}:\d{2}:\d{2}\]", System.Text.RegularExpressions.RegexOptions.Compiled);

    /// <summary>
    /// Log a message at Info level.
    /// </summary>
    public static void Log(string message) => Log(LogLevel.Info, message);

    /// <summary>Log at Debug level — filtered out unless MinLevel ≤ Debug.</summary>
    public static void DebugLog(string message) => Log(LogLevel.Debug, message);

    /// <summary>Log at Warn level.</summary>
    public static void WarnLog(string message) => Log(LogLevel.Warn, message);

    /// <summary>Log at Error level.</summary>
    public static void ErrorLog(string message) => Log(LogLevel.Error, message);

    /// <summary>
    /// Log a message at the specified level.
    ///   GUI process  → fires OnLog immediately + writes PID-tagged line to shared file
    ///   MCP process  → writes plain line to shared file; GUI tail picks it up
    /// </summary>
    public static void Log(LogLevel level, string message)
    {
        if (level < MinLevel || string.IsNullOrWhiteSpace(message)) return;

        string levelTag = level switch
        {
            LogLevel.Debug => "[DBG] ",
            LogLevel.Warn => "[WRN] ",
            LogLevel.Error => "[ERR] ",
            _ => string.Empty
        };
        string display = TimestampPrefixRegex.IsMatch(message)
            ? message
            : $"[{DateTime.Now:HH:mm:ss}] {levelTag}{message}";

        // Always fire OnLog for in-process listeners
        OnLog?.Invoke(display);

        if (IsGuiProcess)
        {
            AppendToSharedFile(GuiPidTag + " " + display);
        }
        else
        {
            AppendToSharedFile(display);
        }
    }

    /// <summary>
    /// Called once in the GUI process (from Loaded event).
    /// Sets IsGuiProcess = true and starts tailing the shared file for cross-process logs.
    /// Also immediately reads any lines already written (e.g. FileWatcher startup log
    /// that fired before Loaded).
    /// </summary>
    public static void StartGuiTail()
    {
        if (_tailStarted) return;
        _tailStarted = true;
        IsGuiProcess = true;

        EnsureLogDirectory();
        ClearSharedLog();

        lock (_fileLock)
        {
            _lastReadPosition = 0;
        }

        // FileSystemWatcher for fast notification when MCP process writes
        try
        {
            string dir = Path.GetDirectoryName(LogFilePath)!;
            _watcher = new FileSystemWatcher(dir, Path.GetFileName(LogFilePath))
            {
                NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += (_, _) => TailNewLines();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"FileSystemWatcher failed to start, falling back to polling: {ex.Message}");
        }

        // 100ms polling fallback (catches FSW misses safely)
        _ = Task.Run(async () =>
        {
            while (true)
            {
                await Task.Delay(100).ConfigureAwait(false);
                TailNewLines();
            }
        });

        // Immediately read anything already in the file (e.g. FileWatcher startup lines)
        TailNewLines();
    }

    /// <summary>Clears the shared log file and resets the read position.</summary>
    public static void ClearSharedLog()
    {
        lock (_fileLock)
        {
            try
            {
                EnsureLogDirectory();
                File.WriteAllText(LogFilePath, string.Empty, Encoding.UTF8);
                _lastReadPosition = 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Failed to clear shared log file: {ex.Message}");
            }
        }
    }

    // ─────────────────────────────────────────────────────────────────────────
    // PRIVATE HELPERS
    // ─────────────────────────────────────────────────────────────────────────

    private static readonly string ActivityLogFilePath = Path.Combine(SharedLogDir, "activity.log");

    private static readonly string MutexName = "Global\\CodexEngineLogMutex";

    private static void AppendToSharedFile(string line)
    {
        using var mutex = new System.Threading.Mutex(false, MutexName);
        bool acquired = false;
        try
        {
            try
            {
                acquired = mutex.WaitOne(3000);
            }
            catch (AbandonedMutexException)
            {
                // Previous holder crashed without releasing; ownership is transferred to us safely
                acquired = true;
            }

            if (!acquired) return;

            lock (_fileLock)
            {
                EnsureLogDirectory();
                using (var fs = new FileStream(
                    LogFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var w = new StreamWriter(fs, Encoding.UTF8))
                {
                    w.WriteLine(line);
                }

                using (var fsAct = new FileStream(
                    ActivityLogFilePath, FileMode.Append, FileAccess.Write, FileShare.ReadWrite))
                using (var wAct = new StreamWriter(fsAct, Encoding.UTF8))
                {
                    wAct.WriteLine(line);
                }
            }
        }
        catch { /* fire-and-forget */ }
        finally
        {
            if (acquired) mutex.ReleaseMutex();
        }
    }

    private static void TailNewLines()
    {
        lock (_fileLock)
        {
            try
            {
                if (!File.Exists(LogFilePath)) return;

                using var fs = new FileStream(
                    LogFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                if (fs.Length <= _lastReadPosition) return;

                fs.Seek(_lastReadPosition, SeekOrigin.Begin);

                using var ms = new MemoryStream();
                int b;
                while ((b = fs.ReadByte()) != -1)
                {
                    _lastReadPosition++;
                    if (b == '\n')
                    {
                        string line = Encoding.UTF8.GetString(ms.ToArray()).TrimEnd('\r');
                        ms.SetLength(0);
                        if (!string.IsNullOrWhiteSpace(line))
                        {
                            // Only ignore logs emitted by the current process to prevent echo duplication
                            if (line.StartsWith(GuiPidTag))
                            {
                                continue;
                            }

                            string displayLine = line;
                            // If it starts with [PID: from another process, strip it for clean display
                            if (line.StartsWith("[PID:"))
                            {
                                int closeBracket = line.IndexOf(']');
                                if (closeBracket != -1)
                                {
                                    displayLine = line.Substring(closeBracket + 1).TrimStart();
                                }
                            }

                            OnLog?.Invoke(displayLine);
                        }
                    }
                    else
                    {
                        ms.WriteByte((byte)b);
                    }
                }

                // If line was incomplete without trailing newline, rewind position for next poll
                if (ms.Length > 0)
                {
                    _lastReadPosition -= ms.Length;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Tail loop error: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Returns start position for reading the shared log file.
    /// Always reads from position 0 to ensure FileWatcher startup lines
    /// and any MCP events written before the Loaded event are displayed.
    /// PID filtering in TailNewLines prevents showing the GUI's own lines twice.
    /// </summary>
    private static long FindRecentStartPosition() => 0;

    private static void EnsureLogDirectory()
    {
        try
        {
            if (!Directory.Exists(SharedLogDir))
                Directory.CreateDirectory(SharedLogDir);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Failed to ensure log directory exists: {ex.Message}");
        }
    }
}
