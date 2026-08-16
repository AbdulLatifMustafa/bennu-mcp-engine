using System;
using System.IO;
using Microsoft.Extensions.Logging;

namespace CodexEngine.Core;

/// <summary>
/// Lightweight custom ILogger implementation writing Error and Critical logs to a local file.
/// </summary>
public class ErrorFileLogger : ILogger
{
    private readonly string _projectPath;
    private readonly string _categoryName;
    private static readonly object _lock = new();

    public ErrorFileLogger(string projectPath, string categoryName)
    {
        _projectPath = string.IsNullOrWhiteSpace(projectPath) ? AppDomain.CurrentDomain.BaseDirectory : projectPath;
        _categoryName = categoryName;
    }

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel logLevel)
    {
        return logLevel == LogLevel.Error || logLevel == LogLevel.Critical;
    }

    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
    {
        if (!IsEnabled(logLevel)) return;

        try
        {
            lock (_lock)
            {
                string logDir = Path.Combine(_projectPath, "Log");
                if (!Directory.Exists(logDir))
                {
                    Directory.CreateDirectory(logDir);
                }

                string logFile = Path.Combine(logDir, "error.log");
                string message = formatter(state, exception);
                string timestamp = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
                string logEntry = $"[{timestamp}] [{logLevel}] [{_categoryName}] {message}";

                if (exception != null)
                {
                    logEntry += $"{Environment.NewLine}Exception: {exception.GetType().FullName}: {exception.Message}{Environment.NewLine}{exception.StackTrace}";
                }
                logEntry += $"{Environment.NewLine}{new string('-', 60)}{Environment.NewLine}";

                File.AppendAllText(logFile, logEntry);
            }
        }
        catch
        {
            // Suppress secondary crashes in the logging system
        }
    }
}

/// <summary>
/// ILoggerProvider creating and managing instances of ErrorFileLogger.
/// </summary>
public class ErrorFileLoggerProvider : ILoggerProvider
{
    private readonly string _projectPath;

    public ErrorFileLoggerProvider(string projectPath)
    {
        _projectPath = projectPath;
    }

    public ILogger CreateLogger(string categoryName)
    {
        return new ErrorFileLogger(_projectPath, categoryName);
    }

    public void Dispose() { }
}
