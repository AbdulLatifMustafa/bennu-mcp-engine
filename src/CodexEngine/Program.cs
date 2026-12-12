using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using CodexEngine.Core;
using CodexEngine.Core.CognitiveState;
using CodexEngine.Gui;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using ModelContextProtocol.Server;

namespace CodexEngine;

/// <summary>
/// Main entry point for CodexEngine daemon background process.
/// Supports CLI flags --install and --uninstall for Windows Service deployment via sc.exe.
/// Design rationale: Windows Service support and BelowNormal priority ensure background execution with minimal system resource overhead.
/// </summary>
public class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    [STAThread]
    public static async Task Main(string[] args)
    {
        bool isExplicitStdio = args != null && args.Contains("--stdio", StringComparer.OrdinalIgnoreCase);
        bool isExplicitGui = args != null && args.Contains("--gui", StringComparer.OrdinalIgnoreCase);
        bool isDaemon = args != null && args.Contains("--daemon", StringComparer.OrdinalIgnoreCase);

        // Auto-detect MCP stdio mode if explicit flag is passed OR if standard input is redirected
        bool isStdioMode = isExplicitStdio || (!isExplicitGui && (isDaemon || Console.IsInputRedirected));

        if (isStdioMode)
        {
            // Redirect standard output to stderr so stdout is strictly clean for MCP JSON-RPC
            Console.SetOut(Console.Error);
        }
        if (args != null && args.Length > 0)
        {
            if (args.Contains("--setup-ide", StringComparer.OrdinalIgnoreCase) || args.Contains("--setup-all", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup(null);
                return;
            }
            if (args.Contains("--setup-antigravity", StringComparer.OrdinalIgnoreCase) || args.Contains("--setup-agy", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("antigravity");
                return;
            }
            if (args.Contains("--setup-claude", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("claude");
                return;
            }
            if (args.Contains("--setup-cursor", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("cursor");
                return;
            }
            if (args.Contains("--setup-vscode", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("vscode");
                return;
            }
            if (args.Contains("--setup-windsurf", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("windsurf");
                return;
            }
            if (args.Contains("--setup-roo", StringComparer.OrdinalIgnoreCase) || args.Contains("--setup-cline", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("roo");
                return;
            }
            if (args.Contains("--setup-zed", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("zed");
                return;
            }
            if (args.Contains("--setup-continue", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("continue");
                return;
            }
            if (args.Contains("--setup-jetbrains", StringComparer.OrdinalIgnoreCase))
            {
                RunIdeSetup("jetbrains");
                return;
            }
            if (args.Contains("--install", StringComparer.OrdinalIgnoreCase))
            {
                InstallWindowsService();
                return;
            }
            if (args.Contains("--uninstall", StringComparer.OrdinalIgnoreCase))
            {
                UninstallWindowsService();
                return;
            }
            if (args.Contains("--stat", StringComparer.OrdinalIgnoreCase))
            {
                PrintStats();
                return;
            }
            if (args.Contains("--snapshot", StringComparer.OrdinalIgnoreCase))
            {
                string? path = args.Length > 1 && !args[1].StartsWith("--") ? args[1] : null;
                SnapshotState(path);
                return;
            }
        }

        var adaptiveErrorBudget = new AdaptiveErrorBudget();

        // Set process priority to BelowNormal to ensure 0% impact on main IDE performance
        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.BelowNormal;
        }
        catch (Exception ex)
        {
            adaptiveErrorBudget.RecordFailure("ProgramProcessPriority", ex);
        }

        string projectPath = CodexConfig.ResolveProjectPath(args ?? Array.Empty<string>());

        // ── Single-Instance Guard: prevent multiple PIDs from racing on the same codex.db ──
        // For stdio mode, scope per process ID to allow multiple MCP clients without mutex conflicts
        string safePathToken = projectPath
            .Replace(Path.DirectorySeparatorChar, '_')
            .Replace(Path.AltDirectorySeparatorChar, '_')
            .Replace(':', '_');
        string mutexName = OperatingSystem.IsWindows()
            ? $"Global\\CodexEngine_{(isStdioMode ? $"stdio_{Environment.ProcessId}" : safePathToken)}"
            : $"CodexEngine_{(isStdioMode ? $"stdio_{Environment.ProcessId}" : safePathToken)}";

        using var singleInstanceMutex = new Mutex(true, mutexName, out bool isFirstInstance);
        if (!isFirstInstance)
        {
            Console.Error.WriteLine($"[SINGLE-INSTANCE] Another CodexEngine process is already running for: {projectPath}. Exiting to prevent database race condition.");
            return;
        }

        var config = new CodexConfig { ProjectPath = projectPath };

        // Resolve explicit watch paths (from codex.json, CLI, or env var)
        var allWatchPaths = CodexConfig.ResolveWatchPaths(args ?? Array.Empty<string>(), projectPath);

        // Auto-discover additional workspaces open in VS Code / Cursor / VSCodium
        var detectedWorkspaces = WorkspaceDetector.DetectActiveWorkspaces(maxAgeHours: 72);
        foreach (var ws in detectedWorkspaces)
        {
            if (!allWatchPaths.Contains(ws, StringComparer.OrdinalIgnoreCase))
                allWatchPaths.Add(ws);
        }

        // Store extra paths (everything except the primary projectPath)
        config.WatchPaths = allWatchPaths
            .Where(p => !p.Equals(projectPath, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var builder = Host.CreateApplicationBuilder(args);

        // In stdio mode: switch to Workstation GC (low-memory) and cap heap to prevent OOM
        if (isStdioMode)
        {
            System.Runtime.GCSettings.LatencyMode = System.Runtime.GCLatencyMode.Batch;
            // Request conservative GC — keeps RSS low for MCP tool use
            System.Runtime.GCSettings.LargeObjectHeapCompactionMode =
                System.Runtime.GCLargeObjectHeapCompactionMode.CompactOnce;
        }

        // Redirect all console host logs to stderr so stdout is 100% clean for MCP stdio JSON-RPC transport
        builder.Logging.ClearProviders();
        builder.Logging.AddFilter("ModelContextProtocol", Microsoft.Extensions.Logging.LogLevel.Warning);
        builder.Logging.AddFilter("Microsoft", Microsoft.Extensions.Logging.LogLevel.Warning);
        builder.Logging.AddConsole(options =>
        {
            options.LogToStandardErrorThreshold = Microsoft.Extensions.Logging.LogLevel.Trace;
        });
        builder.Logging.AddProvider(new CodexEngine.Core.ErrorFileLoggerProvider(projectPath));

        builder.Services.AddWindowsService(options =>
        {
            options.ServiceName = "CodexEngine";
        });

        // Register core, error budget & persistence services
        builder.Services.AddSingleton(config);
        builder.Services.AddSingleton(adaptiveErrorBudget);
        builder.Services.AddSingleton<ServerContext>();
        builder.Services.AddSingleton(sp => new IgnoreFilter(config, adaptiveErrorBudget));
        builder.Services.AddSingleton(sp => new Database(config));
        builder.Services.AddSingleton<WriteBatcher>();
        builder.Services.AddHostedService(sp => sp.GetRequiredService<WriteBatcher>());

        // ── Core Parser & Simple Singletons ──────────────────────────────────
        builder.Services.AddSingleton<RoslynCodeAnalyzer>();
        builder.Services.AddSingleton<SnapshotManager>();
        builder.Services.AddSingleton<GitDiffInspector>();
        builder.Services.AddSingleton<CognitiveReasoningEngine>();
        builder.Services.AddSingleton<SelfAttentionEngine>();
        builder.Services.AddSingleton<CodeGraphAnalyzer>();
        builder.Services.AddSingleton<ThompsonSamplingLearner>();
        builder.Services.AddSingleton<CascadeRefactoringSimulator>();
        builder.Services.AddSingleton<LocalVectorSemanticCache>();
        builder.Services.AddSingleton<HierarchicalTaskPlanner>();
        builder.Services.AddSingleton<BidirectionalPredictiveCoder>();
        builder.Services.AddSingleton<ContrastiveLearningEngine>();
        builder.Services.AddSingleton<MetaLearningAdapter>();
        builder.Services.AddSingleton<SymbolicConstraintVerifier>();
        builder.Services.AddSingleton<IntentRecognizer>();
        builder.Services.AddSingleton<MultiAgentCommitteeReasoner>();
        builder.Services.AddSingleton<PolyglotLspAnalyzer>();
        builder.Services.AddSingleton<TreeSitterPolyglotAnalyzer>();
        builder.Services.AddSingleton<CognitiveBlackboardBridge>();
        builder.Services.AddSingleton<DataFlowAnalyzer>();
        builder.Services.AddSingleton<AnomalyDetector>();

        // Register semantic backends under ILanguageSemanticBackend for collection injection
        builder.Services.AddSingleton<ILanguageSemanticBackend, CSharpSemanticBackend>();
        builder.Services.AddSingleton<ILanguageSemanticBackend, PythonSemanticBackend>();
        builder.Services.AddSingleton<ILanguageSemanticBackend, TypeScriptSemanticBackend>();
        builder.Services.AddSingleton<ILanguageSemanticBackend, RustSemanticBackend>();

        // Register reality auditors, validators, and analyzers
        builder.Services.AddSingleton<DeepSemanticRealityAuditor>();
        builder.Services.AddSingleton<BackendSemanticRealityAuditor>();
        builder.Services.AddSingleton<UniversalLanguageRealityAuditor>();
        builder.Services.AddSingleton<McpResultVerificationEngine>();
        builder.Services.AddSingleton<MultiFileSemanticEngine>();
        builder.Services.AddSingleton<CrossLanguageAnalyzer>();
        builder.Services.AddSingleton<CodeMcpConnectionVerifier>();
        builder.Services.AddSingleton<IntelligentFixer>();
        builder.Services.AddSingleton<TreeSitterLibraryRealityAuditor>();
        builder.Services.AddSingleton<RuntimeCorrelationEngine>();
        builder.Services.AddSingleton<PerformanceVerifier>(sp => new PerformanceVerifier(sp.GetRequiredService<AdaptiveErrorBudget>()));
        builder.Services.AddHostedService<MemoryPressureMonitor>();

        // ── TendencyStore & MarkovBehavior — DI resolves WriteBatcher+Database automatically ─
        builder.Services.AddSingleton<TendencyStore>(sp => new TendencyStore(
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>(),
            errorBudget: sp.GetRequiredService<AdaptiveErrorBudget>(),
            serverContext: sp.GetRequiredService<ServerContext>()));
        builder.Services.AddSingleton<MarkovBehavior>();

        // ── Persistence-wired services — explicit factory to inject WriteBatcher+Database ──
        builder.Services.AddSingleton<EpisodicWorkingMemory>(sp => new EpisodicWorkingMemory(
            maxWorkingMemorySize: 32,
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        builder.Services.AddSingleton<CausalInferenceEngine>(sp => new CausalInferenceEngine(
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        builder.Services.AddSingleton<TemporalPatternMiner>(sp => new TemporalPatternMiner(
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        builder.Services.AddSingleton<BayesianBeliefRevisionEngine>(sp => new BayesianBeliefRevisionEngine(
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        builder.Services.AddSingleton<DebuggingSentinel>(sp => new DebuggingSentinel(
            config: sp.GetRequiredService<CodexConfig>(),
            thresholds: null,
            errorBudget: sp.GetRequiredService<AdaptiveErrorBudget>(),
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>(),
            serverContext: sp.GetRequiredService<ServerContext>()));

        // ── Cognitive State & Execution Engine ────────────────────────────────
        builder.Services.AddSingleton<CognitiveBlackboard>(sp => new CognitiveBlackboard(
            writeBatcher: sp.GetRequiredService<WriteBatcher>(),
            database: sp.GetRequiredService<Database>()));

        builder.Services.AddSingleton<ActionExecutionEngine>();
        
        builder.Services.AddSingleton<GoalPlanManager>();

        builder.Services.AddSingleton<EngineeringCognitiveCore>();
        builder.Services.AddSingleton<RuntimeObservationStore>(sp =>
            sp.GetRequiredService<EngineeringCognitiveCore>().ObservationStore);
        builder.Services.AddSingleton<RealityCorrelationEngine>();

        // ── UnifiedIntelligencePipeline — explicit factory to inject WriteBatcher+projectPath ─
        builder.Services.AddSingleton<UnifiedIntelligencePipeline>(sp => new UnifiedIntelligencePipeline(
            roslynAnalyzer:    sp.GetRequiredService<RoslynCodeAnalyzer>(),
            polyglotAnalyzer:  sp.GetRequiredService<TreeSitterPolyglotAnalyzer>(),
            dataFlowAnalyzer:  sp.GetRequiredService<DataFlowAnalyzer>(),
            anomalyDetector:   sp.GetRequiredService<AnomalyDetector>(),
            constraintVerifier:sp.GetRequiredService<SymbolicConstraintVerifier>(),
            attentionEngine:   sp.GetRequiredService<SelfAttentionEngine>(),
            bayesianEngine:    sp.GetRequiredService<BayesianBeliefRevisionEngine>(),
            episodicMemory:    sp.GetRequiredService<EpisodicWorkingMemory>(),
            metaLearner:       sp.GetRequiredService<MetaLearningAdapter>(),
            committee:         sp.GetRequiredService<MultiAgentCommitteeReasoner>(),
            intentRecognizer:  sp.GetRequiredService<IntentRecognizer>(),
            tendencyStore:     sp.GetRequiredService<TendencyStore>(),
            vectorCache:       sp.GetRequiredService<LocalVectorSemanticCache>(),
            thompsonSampler:   sp.GetRequiredService<ThompsonSamplingLearner>(),
            codeGraph:         sp.GetRequiredService<CodeGraphAnalyzer>(),
            writeBatcher:      sp.GetRequiredService<WriteBatcher>(),
            projectPath:       projectPath,
            database:          sp.GetRequiredService<Database>(),
            causalEngine:      sp.GetRequiredService<CausalInferenceEngine>(),
            temporalMiner:     sp.GetRequiredService<TemporalPatternMiner>(),
            taskPlanner:       sp.GetRequiredService<HierarchicalTaskPlanner>(),
            blackboard:        sp.GetRequiredService<CognitiveBlackboard>(),
            planManager:       sp.GetRequiredService<GoalPlanManager>(),
            cognitiveCore:     sp.GetRequiredService<EngineeringCognitiveCore>(),
            cognitiveReasoningEngine: sp.GetRequiredService<CognitiveReasoningEngine>(),
            predictiveCoder:   sp.GetRequiredService<BidirectionalPredictiveCoder>(),
            contrastiveLearner:sp.GetRequiredService<ContrastiveLearningEngine>(),
            performanceVerifier: sp.GetRequiredService<PerformanceVerifier>(),
            blackboardBridge:   sp.GetRequiredService<CognitiveBlackboardBridge>(),
            intelligentFixer:   sp.GetRequiredService<IntelligentFixer>()));

        // ── Watcher services — skipped in stdio mode (tools are on-demand, no background scanning needed) ──
        if (!isStdioMode)
        {
            builder.Services.AddHostedService(sp => new FileWatcher(
                config:          sp.GetRequiredService<CodexConfig>(),
                ignoreFilter:    sp.GetRequiredService<IgnoreFilter>(),
                markovBehavior:  sp.GetRequiredService<MarkovBehavior>(),
                tendencyStore:   sp.GetRequiredService<TendencyStore>(),
                sentinel:        sp.GetRequiredService<DebuggingSentinel>(),
                snapshotManager: sp.GetRequiredService<SnapshotManager>(),
                analyzer:        sp.GetRequiredService<RoslynCodeAnalyzer>(),
                pipeline:        sp.GetRequiredService<UnifiedIntelligencePipeline>(),
                logger:          null,
                errorBudget:     sp.GetRequiredService<AdaptiveErrorBudget>()));

            builder.Services.AddHostedService(sp => new GitWatcher(
                config:         sp.GetRequiredService<CodexConfig>(),
                writeBatcher:   sp.GetRequiredService<WriteBatcher>(),
                episodicMemory: sp.GetRequiredService<EpisodicWorkingMemory>(),
                causalEngine:   sp.GetRequiredService<CausalInferenceEngine>(),
                temporalMiner:  sp.GetRequiredService<TemporalPatternMiner>(),
                logger:         null,
                errorBudget:    sp.GetRequiredService<AdaptiveErrorBudget>()));
        }

        // Register MCP layer
        builder.Services.AddSingleton<CodexMcpTools>(sp => new CodexMcpTools(
            tendencyStore:    sp.GetRequiredService<TendencyStore>(),
            markovBehavior:   sp.GetRequiredService<MarkovBehavior>(),
            snapshotManager:  sp.GetRequiredService<SnapshotManager>(),
            config:           sp.GetRequiredService<CodexConfig>(),
            gitDiffInspector: sp.GetRequiredService<GitDiffInspector>(),
            pipeline:         sp.GetRequiredService<UnifiedIntelligencePipeline>(),
            causalEngine:     sp.GetRequiredService<CausalInferenceEngine>(),
            episodicMemory:   sp.GetRequiredService<EpisodicWorkingMemory>(),
            committeeReasoner:sp.GetRequiredService<MultiAgentCommitteeReasoner>(),
            temporalMiner:    sp.GetRequiredService<TemporalPatternMiner>(),
            cascadeSimulator: sp.GetRequiredService<CascadeRefactoringSimulator>(),
            cognitiveCore:    sp.GetRequiredService<EngineeringCognitiveCore>(),
            codeGraph:        sp.GetRequiredService<CodeGraphAnalyzer>(),
            deepSemanticRealityAuditor:      sp.GetRequiredService<DeepSemanticRealityAuditor>(),
            backendSemanticRealityAuditor:   sp.GetRequiredService<BackendSemanticRealityAuditor>(),
            universalLanguageRealityAuditor: sp.GetRequiredService<UniversalLanguageRealityAuditor>(),
            mcpResultVerificationEngine:     sp.GetRequiredService<McpResultVerificationEngine>(),
            multiFileSemanticEngine:         sp.GetRequiredService<MultiFileSemanticEngine>(),
            crossLanguageAnalyzer:           sp.GetRequiredService<CrossLanguageAnalyzer>(),
            codeMcpConnectionVerifier:       sp.GetRequiredService<CodeMcpConnectionVerifier>(),
            treeSitterLibraryRealityAuditor: sp.GetRequiredService<TreeSitterLibraryRealityAuditor>(),
            runtimeCorrelationEngine:        sp.GetRequiredService<RuntimeCorrelationEngine>(),
            intelligentFixer:                sp.GetRequiredService<IntelligentFixer>()));
        builder.Services.AddSingleton<CodexMcpResources>(sp => new CodexMcpResources(
            tendencyStore:    sp.GetRequiredService<TendencyStore>(),
            sentinel:         sp.GetRequiredService<DebuggingSentinel>(),
            config:           sp.GetRequiredService<CodexConfig>(),
            cognitiveCore:    sp.GetRequiredService<EngineeringCognitiveCore>(),
            codeGraph:        sp.GetRequiredService<CodeGraphAnalyzer>(),
            verificationEngine: sp.GetRequiredService<McpSelfVerificationEngine>()));
        builder.Services.AddSingleton<CodexMcpPrompts>();
        builder.Services.AddSingleton<CodexMcpSampling>();

        // Register WPF Dashboard GUI
        builder.Services.AddSingleton<CodexDashboardWindow>();
        builder.Services.AddSingleton<McpSelfVerificationEngine>();

        builder.Services.Configure<Microsoft.Extensions.Hosting.HostOptions>(options =>
        {
            options.BackgroundServiceExceptionBehavior = Microsoft.Extensions.Hosting.BackgroundServiceExceptionBehavior.Ignore;
        });

        builder.Services.AddMcpServer()
            .WithToolsFromAssembly(typeof(Program).Assembly)
            .WithPromptsFromAssembly(typeof(Program).Assembly)
            .WithResourcesFromAssembly(typeof(Program).Assembly)
            .WithStdioServerTransport();

        // Override default Stdio transport with adaptive dual-mode NDJSON / Content-Length Header Framed transport
        builder.Services.AddSingleton<ModelContextProtocol.Protocol.ITransport>(sp =>
        {
            var framingState = new CodexEngine.Mcp.McpStdioHeaderTransport.FramingState(defaultUseContentLength: false);
            var framedInput = new CodexEngine.Mcp.McpStdioHeaderTransport.HeaderFramedInputStream(Console.OpenStandardInput(), framingState);
            var framedOutput = new CodexEngine.Mcp.McpStdioHeaderTransport.HeaderFramedOutputStream(Console.OpenStandardOutput(), framingState);
            return new ModelContextProtocol.Server.StreamServerTransport(framedInput, framedOutput);
        });

        var host = builder.Build();

        // Layer 18: Startup Diagnostic Self-VerificationSweep
        try
        {
            var verificationEngine = host.Services.GetRequiredService<McpSelfVerificationEngine>();
            var report = verificationEngine.RunDiagnosticSweep();
            if (!report.AllHealthy)
            {
                Console.Error.WriteLine("[MCP HEALTH WARNING] Degraded services detected at startup!");
                foreach (var diag in report.Diagnostics.Where(d => !d.IsHealthy))
                {
                    Console.Error.WriteLine($"  ├─ {diag.ComponentName} FAILED: {diag.Details} ({diag.LatencyMs:F1}ms)");
                }
            }
            else
            {
                Console.Error.WriteLine("[MCP HEALTH SUCCESS] All DI, database, and resource layers are fully verified.");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[MCP HEALTH CRITICAL] Diagnostics failed to initialize: {ex.Message}");
        }

        // ── Load persisted symbol index & background auto-seed on cold start ──
        try
        {
            var db = host.Services.GetRequiredService<Database>();
            ProjectSymbolIndex.Load(db);
            EngineLogStream.Log($"[STARTUP] Loaded {ProjectSymbolIndex.Count} symbols from symbol_index table.");

            if (ProjectSymbolIndex.Count == 0 && !string.IsNullOrWhiteSpace(projectPath) && Directory.Exists(projectPath))
            {
                // Auto-seed symbol index in background for standalone cold start
                _ = Task.Run(() =>
                {
                    try
                    {
                        var mcpTools = host.Services.GetService<CodexMcpTools>();
                        mcpTools?.ReindexSymbols(projectPath);
                    }
                    catch (Exception ex) { EngineLogStream.Log($"[STARTUP] Auto-seed reindex background error: {ex.Message}"); }
                });
            }
        }
        catch (Exception ex)
        {
            EngineLogStream.Log($"[STARTUP] Symbol index load skipped (table may be empty): {ex.Message}");
        }

        // ── Graceful shutdown: flush batcher + save symbols + close DB ──
        var dbForShutdown = host.Services.GetRequiredService<Database>();
        var batcherForShutdown = host.Services.GetRequiredService<WriteBatcher>();
        var shutdownTokenSrc = new CancellationTokenSource();
        int shutdownRan = 0;

        async Task ShutdownAsync()
        {
            if (Interlocked.Exchange(ref shutdownRan, 1) != 0) return;

            try
            {
                using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                await batcherForShutdown.FlushAsync(timeoutCts.Token).ConfigureAwait(false);
                EngineLogStream.Log("[SHUTDOWN] WriteBatcher flushed.");
            }
            catch (Exception ex) { EngineLogStream.Log($"[SHUTDOWN] Batcher flush failed: {ex.Message}"); }
            try { ProjectSymbolIndex.Save(dbForShutdown); EngineLogStream.Log($"[SHUTDOWN] Saved {ProjectSymbolIndex.Count} symbols."); }
            catch (Exception ex) { EngineLogStream.Log($"[SHUTDOWN] Symbol save failed: {ex.Message}"); }
        }

        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            shutdownTokenSrc.Cancel();
            ShutdownAsync().GetAwaiter().GetResult();
        };
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            shutdownTokenSrc.Cancel();
            ShutdownAsync().GetAwaiter().GetResult();
        };

        var mcpServer = host.Services.GetService<McpServer>();
        if (mcpServer != null)
        {
            host.Services.GetRequiredService<ServerContext>().SetServer(mcpServer);
        }

        bool launchGui = isExplicitGui || (!isStdioMode && Environment.UserInteractive && !Console.IsInputRedirected);

        if (launchGui)
        {
            FreeConsole(); // Detach command prompt window programmatically when in GUI mode
            var guiThread = new Thread(() =>
            {
                var window = host.Services.GetRequiredService<CodexDashboardWindow>();
                _ = Task.Run(async () =>
                {
                    await Task.Delay(100);
                    await host.RunAsync();
                });
                var app = new System.Windows.Application();
                app.Run(window);
            });
            guiThread.SetApartmentState(ApartmentState.STA);
            guiThread.Start();
            guiThread.Join();
        }
        else
        {
            EngineLogStream.Log($"[MCP Server] Background daemon active & connected to IDE for: {projectPath}");
            await host.RunAsync().ConfigureAwait(false);
        }
    }

    private static void InstallWindowsService()
    {
        try
        {
            string exePath = Environment.ProcessPath
                             ?? Process.GetCurrentProcess().MainModule?.FileName
                             ?? AppContext.BaseDirectory;

            Console.WriteLine($"Installing CodexEngine Windows Service via sc.exe for path: {exePath}");

            var startInfo = new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = $"create CodexEngine binPath= \"\"{exePath}\"\" start= auto",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            };

            using var proc = Process.Start(startInfo);
            proc?.WaitForExit();

            string output = proc?.StandardOutput.ReadToEnd() ?? string.Empty;
            Console.WriteLine(output);
            Console.WriteLine("CodexEngine Windows Service installation completed.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to install Windows Service: {ex.Message}");
        }
    }

    private static void UninstallWindowsService()
    {
        try
        {
            Console.WriteLine("Uninstalling CodexEngine Windows Service via sc.exe...");

            var stopInfo = new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = "stop CodexEngine",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using (var stopProc = Process.Start(stopInfo))
            {
                stopProc?.WaitForExit();
            }

            var deleteInfo = new ProcessStartInfo
            {
                FileName = "sc.exe",
                Arguments = "delete CodexEngine",
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true
            };
            using (var deleteProc = Process.Start(deleteInfo))
            {
                deleteProc?.WaitForExit();
                string output = deleteProc?.StandardOutput.ReadToEnd() ?? string.Empty;
                Console.WriteLine(output);
            }

            Console.WriteLine("CodexEngine Windows Service uninstallation completed.");
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Failed to uninstall Windows Service: {ex.Message}");
        }
    }

    private static void PrintStats()
    {
        Console.WriteLine("=== CodexEngine Stats ===");
        Console.WriteLine($"Symbols in ProjectSymbolIndex: {ProjectSymbolIndex.Count}");
        Console.WriteLine($"Language shapes cached: {Parser.LanguageShapeInferer.CachedCount}");
        Console.WriteLine($"Active feedback entries: {ActiveLearner.TotalFeedback}");
        Console.WriteLine($"Grammar registry count: {TreeSitterGrammarRegistry.Instance.GetAllRegisteredGrammars().Count}");
    }

    private static void SnapshotState(string? path)
    {
        string outPath = path ?? Path.Combine(AppContext.BaseDirectory, "state_snapshot.json");
        var snapshot = new
        {
            SymbolCount = ProjectSymbolIndex.Count,
            FeedbackCount = ActiveLearner.TotalFeedback,
            Languages = TreeSitterGrammarRegistry.Instance.GetAllRegisteredGrammars().Count,
            Timestamp = DateTime.UtcNow
        };
        File.WriteAllText(outPath,
            System.Text.Json.JsonSerializer.Serialize(snapshot, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"State snapshot saved to: {outPath}");
    }

    private static void RunIdeSetup(string? specificIde)
    {
        Console.WriteLine("=================================================");
        Console.WriteLine("   Bennu MCP Server - 1-Click IDE Auto-Setup    ");
        Console.WriteLine("=================================================");

        string currentExe = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "Bennu.exe");
        string currentWorkspace = Directory.GetCurrentDirectory();

        List<IdeConfigurator.SetupResult> results;
        if (string.Equals(specificIde, "antigravity", StringComparison.OrdinalIgnoreCase) || string.Equals(specificIde, "agy", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupAntigravity(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "claude", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupClaudeDesktop(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "cursor", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupCursor(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "vscode", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupVsCode(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "windsurf", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupWindsurf(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "roo", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult>
            {
                IdeConfigurator.SetupRooCode(currentExe, currentWorkspace),
                IdeConfigurator.SetupCline(currentExe, currentWorkspace)
            };
        }
        else if (string.Equals(specificIde, "zed", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupZed(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "continue", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupContinue(currentExe, currentWorkspace) };
        }
        else if (string.Equals(specificIde, "jetbrains", StringComparison.OrdinalIgnoreCase))
        {
            results = new List<IdeConfigurator.SetupResult> { IdeConfigurator.SetupJetBrains(currentExe, currentWorkspace) };
        }
        else
        {
            results = IdeConfigurator.SetupAll(currentExe, currentWorkspace);
        }

        foreach (var res in results)
        {
            if (res.Success)
            {
                Console.ForegroundColor = ConsoleColor.Green;
                Console.WriteLine($"[SUCCESS] {res.IdeName}: {res.Message}");
            }
            else
            {
                Console.ForegroundColor = ConsoleColor.Yellow;
                Console.WriteLine($"[SKIPPED/FAILED] {res.IdeName}: {res.Message}");
            }
        }
        Console.ResetColor();
        Console.WriteLine("=================================================");
        Console.WriteLine("Setup complete. Restart or reload your IDE to start using Bennu!");
    }
}
