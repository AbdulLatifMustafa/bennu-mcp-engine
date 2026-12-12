using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Xunit;
using Xunit.Abstractions;
using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Mcp;
using CodexEngine.Parser;
using CodexEngine.Persistence;
using CodexEngine.Sentinel;
using CodexEngine.Session;
using CodexEngine.Watcher;
using Microsoft.Data.Sqlite;
using System.Collections.Generic;

namespace CodexEngine.Tests;

public class DeepCognitiveWorkflowSimulation
{
    private readonly ITestOutputHelper _output;

    public DeepCognitiveWorkflowSimulation(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void TestMcpAssistedRefactoringOfComplexScheduler()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("MCP-ASSISTED COMPLEX SCHEDULER REFACTORING TEST");
        _output.WriteLine("======================================================================");

        // 1. Initialize core cognitive services
        var roslyn = new RoslynCodeAnalyzer();
        var dataFlow = new DataFlowAnalyzer();
        var constraint = new SymbolicConstraintVerifier();
        var committee = new MultiAgentCommitteeReasoner(roslyn, dataFlow);
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var reasoning = new CognitiveReasoningEngine();

        // 2. Define a highly complex Task Scheduler code with multiple structural problems:
        // - SEC001: Hardcoded sensitive ApiKey "AKIA..."
        // - SYM002: Leaked StreamWriter resource (StreamWriter not disposed)
        // - Thread Contention: FetchDataAsync().Result blocking call (locks up ThreadPool thread)
        // - Obsolete style: Heavy class instead of clean records, high nesting complexity
        string complexBrokenScheduler = """
            using System;
            using System.IO;
            using System.Threading;
            using System.Threading.Tasks;

            public class ComplexTaskScheduler
            {
                private const string SecretApiKey = "AKIAIOSFODNN7EXAMPLE_API_KEY";
                private readonly object _lockObj = new object();

                public void ProcessTask(string taskId, string payload)
                {
                    lock (_lockObj)
                    {
                        // THREAD CONTENTION: Blocking .Result call!
                        var result = FetchDataAsync().Result;

                        var writer = new StreamWriter("scheduler.log"); // LEAK: StreamWriter not disposed!
                        writer.WriteLine($"Task {taskId} started.");

                        string query = "SELECT * FROM Tasks WHERE Payload = '" + payload + "'";
                        ExecuteRaw(query);
                    }
                }

                private async Task<string> FetchDataAsync()
                {
                    return await Task.FromResult("Data");
                }

                private void ExecuteRaw(string query)
                {
                    Console.WriteLine("Executing: " + query);
                }
            }
            """;

        _output.WriteLine("\n--- Step 6.1: MCP Assistant analyzes the broken Task Scheduler ---");
        
        // Audit AST, Security rules, and Symbolic constraints
        var astResult = roslyn.AnalyzeCode(complexBrokenScheduler);
        var constraintsResult = constraint.VerifyConstraints("ComplexTaskScheduler.cs", complexBrokenScheduler);
        var committeeDecision = committee.EvaluateProposal("P_BROKEN_SCHEDULER", complexBrokenScheduler);

        _output.WriteLine(committeeDecision.ConsensusSummary);
        foreach (var vote in committeeDecision.AgentVotes)
        {
            _output.WriteLine($"  * [{vote.AgentName}] Score: {vote.Score:P0} | Verdict: {(vote.ApproveProposal ? "APPROVED ✅" : "REJECTED ❌")} | {vote.Rationale}");
        }

        // Verify the MCP assistant detected the flaws
        Assert.False(committeeDecision.FinalApproved);
        Assert.Contains("SEC001_HARDCODED_SECRET", astResult.SecurityFindings.Select(f => f.RuleId));
        Assert.Contains("SYM002_DISPOSAL_INVARIANT", constraintsResult.Violations.Select(v => v.ConstraintRuleId));

        // 3. Propose a Modern Healed Task Scheduler (assisting the developer):
        // - Parameterizes the ApiKey externally
        // - Uses SemaphoreSlim and await Task.Delay() for lock-free rate limiting
        // - Uses async StreamWriter inside a using declaration
        // - Uses clean primary constructors and records
        string healedModernScheduler = """
            using System;
            using System.IO;
            using System.Threading;
            using System.Threading.Tasks;

            public record TaskPayload(string TaskId, string Payload);

            public class ComplexTaskScheduler(string apiKey)
            {
                private readonly SemaphoreSlim _semaphore = new SemaphoreSlim(1, 1);

                public async Task ProcessTaskAsync(TaskPayload task)
                {
                    await _semaphore.WaitAsync();
                    try
                    {
                        // Lock-free delay
                        await Task.Delay(100);

                        // Safe disposal using using var declaration
                        using var writer = new StreamWriter("scheduler.log");
                        await writer.WriteLineAsync($"Task {task.TaskId} started.");

                        string query = "SELECT * FROM Tasks WHERE Payload = @Payload";
                        ExecuteRaw(query, task.Payload);
                    }
                    finally
                    {
                        _semaphore.Release();
                    }
                }

                private void ExecuteRaw(string query, string param)
                {
                    Console.WriteLine($"Executing: {query} with Param: {param}");
                }
            }
            """;

        _output.WriteLine("\n--- Step 6.2: MCP Assistant evaluates the refactored code alternative ---");

        var candidates = new List<(string Id, string Description, string Code, IReadOnlyList<string> Features)>
        {
            ("H_BROKEN_SCHEDULER", "Original Scheduler with lock contention and key leak", complexBrokenScheduler, new[] { "baseline" }),
            ("H_HEALED_SCHEDULER", "Modern async lock-free scheduler with records", healedModernScheduler, new[] { "prefers_async_await", "prefers_record_types" })
        };

        // Dev tendencies profile favoring modern patterns
        var devProfile = new Dictionary<string, double>
        {
            { "prefers_async_await", 0.96 },
            { "prefers_record_types", 0.96 }
        };

        var reasoningResult = reasoning.ReasonOverHypotheses("ComplexTaskScheduler.cs", candidates, devProfile);
        _output.WriteLine(reasoningResult.RecommendedTrajectory);
        foreach (var h in reasoningResult.Hypotheses)
        {
            _output.WriteLine($"  * Hypothesis [{h.HypothesisId}] Probability: {h.SoftmaxProbability:P0} | Attractor Energy: {h.HopfieldEnergy:F3} | Q-Score: {h.QScore:F3}");
        }

        // Assert that the assistant successfully recommends the modern healed code
        Assert.Equal("H_HEALED_SCHEDULER", reasoningResult.SelectedHypothesisId);
        var bestHyp = reasoningResult.Hypotheses.First(h => h.HypothesisId == "H_HEALED_SCHEDULER");
        Assert.True(bestHyp.SoftmaxProbability > 0.50);

        // 4. Verify downstream compilation safety of the healed scheduler
        _output.WriteLine("\n--- Step 6.3: Simulating downstream compilation safety checker ---");
        var cascadeResult = cascade.SimulateRefactoring("ComplexTaskScheduler.cs", complexBrokenScheduler, healedModernScheduler);
        _output.WriteLine(cascadeResult.SimulationSummary);
        
        Assert.True(cascadeResult.DryRunBuildPassed);
        _output.WriteLine("MCP Assistant successfully verified that the refactored scheduler is secure, optimized, and compile-safe!");
    }

    [Fact]
    public async Task TestSelfHealingRefactoringLoop()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("DYNAMIC SELF-HEALING REFACTORING LOOP & ATTRACTOR STABILITY TEST");
        _output.WriteLine("======================================================================");

        // 1. Setup temporary database & core services
        string tempDir = Path.Combine(Path.GetTempPath(), $"self_healing_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_healing.db");

        var config = new CodexConfig { ProjectPath = tempDir };
        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var sentinel = new DebuggingSentinel(config, null, null, batcher, db);

        var roslyn = new RoslynCodeAnalyzer();
        var dataFlow = new DataFlowAnalyzer();
        var constraint = new SymbolicConstraintVerifier();
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var reasoningEngine = new CognitiveReasoningEngine();

        // =========================================================================
        // STEP 1: Developer writes vulnerable code with multiple flaws
        // =========================================================================
        _output.WriteLine("\n--- Step 5.1: Developer saves code with SQLi and missing disposal ---");
        string brokenFile = Path.Combine(tempDir, "OrderService.cs");
        string brokenCode = """
            using System;
            using System.IO;
            public class OrderService {
                public void CompleteOrder(string orderId, string amount) {
                    var writer = new StreamWriter("order.log"); // SYM002: Not disposed!
                    writer.WriteLine($"Order: {orderId}");

                    // SEC002: SQL Injection concatenation risk
                    string sql = "SELECT * FROM Orders WHERE Id = '" + orderId + "'";
                    ExecuteSql(sql);
                }
                private void ExecuteSql(string query) {}
            }
            """;

        // Audit the broken code using local tools
        var analysis = roslyn.AnalyzeCode(brokenCode);
        var constraintsCheck = constraint.VerifyConstraints(brokenFile, brokenCode);

        // Push struggle signals to sentinel
        foreach (var finding in analysis.SecurityFindings)
        {
            sentinel.ReportStruggle(brokenFile, finding.RuleId);
        }
        foreach (var violation in constraintsCheck.Violations)
        {
            sentinel.ReportStruggle(brokenFile, violation.ConstraintRuleId);
        }

        var initialIntensity = sentinel.GetStruggleIntensityMetric();
        _output.WriteLine($"Initial Struggle Intensity: {initialIntensity.StruggleIntensity:F2} | High Struggle: {initialIntensity.IsHighStruggle}");
        _output.WriteLine($"Active Struggles logged: {string.Join(", ", initialIntensity.ActiveSignals)}");

        Assert.True(initialIntensity.StruggleIntensity > 0.0);
        Assert.Contains("SEC002_SQL_INJECTION_RISK", initialIntensity.ActiveSignals);
        Assert.Contains("SYM002_DISPOSAL_INVARIANT", initialIntensity.ActiveSignals);

        // =========================================================================
        // STEP 2: Feed back developer tendencies (async and records)
        // =========================================================================
        _output.WriteLine("\n--- Step 5.2: Feed back high-confidence styling tendencies to DB ---");
        string scope = "default";
        for (int i = 0; i < 22; i++)
        {
            store.Observe(scope, "prefers_async_await", accepted: true);
            store.Observe(scope, "prefers_record_types", accepted: true);
        }
        var devProfile = store.GetTendencyProfile(scope);
        Assert.Contains("prefers_async_await", devProfile.Keys);
        Assert.Contains("prefers_record_types", devProfile.Keys);

        // =========================================================================
        // STEP 3: Automated Self-Healing Generation & Attractor Energy Selection
        // =========================================================================
        _output.WriteLine("\n--- Step 5.3: Evaluating self-healing hypotheses via Hopfield Energy & MCTS ---");

        // Hypothesis 1: Fixes vulnerabilities, but uses legacy blocking/class syntax (Low alignment with tendencies)
        string healedLegacyCode = """
            using System;
            using System.IO;
            public class OrderService {
                public void CompleteOrder(string orderId, string amount) {
                    using (var writer = new StreamWriter("order.log")) { // Fixed disposal!
                        writer.WriteLine($"Order: {orderId}");
                    }
                    // Fixed SQLi: parameterized query
                    string sql = "SELECT * FROM Orders WHERE Id = @OrderId";
                    ExecuteSql(sql, orderId);
                }
                private void ExecuteSql(string query, string param) {}
            }
            """;

        // Hypothesis 2: Fixes vulnerabilities, AND uses modern record/async syntax (High alignment with tendencies)
        string healedModernCode = """
            using System;
            using System.IO;
            using System.Threading.Tasks;
            public record OrderDetails(string OrderId, string Amount);
            public class OrderService {
                public async Task CompleteOrderAsync(OrderDetails order) {
                    using (var writer = new StreamWriter("order.log")) { // Fixed disposal!
                        await writer.WriteLineAsync($"Order: {order.OrderId}");
                    }
                    // Fixed SQLi: parameterized query
                    string sql = "SELECT * FROM Orders WHERE Id = @OrderId";
                    ExecuteSql(sql, order.OrderId);
                }
                private void ExecuteSql(string query, string param) {}
            }
            """;

        var hypotheses = new List<(string Id, string Description, string Code, IReadOnlyList<string> Features)>
        {
            ("H_LEGACY_HEAL", "Legacy styling healed code", healedLegacyCode, new[] { "baseline" }),
            ("H_MODERN_HEAL", "Modern record & async await healed code", healedModernCode, new[] { "prefers_record_types", "prefers_async_await" })
        };

        var reasoningResult = reasoningEngine.ReasonOverHypotheses(brokenFile, hypotheses, devProfile);
        _output.WriteLine(reasoningResult.RecommendedTrajectory);
        foreach (var h in reasoningResult.Hypotheses)
        {
            _output.WriteLine($"  * Hypothesis [{h.HypothesisId}] Probability: {h.SoftmaxProbability:P0} | Attractor Energy: {h.HopfieldEnergy:F3} | Q-Score: {h.QScore:F3}");
        }

        // Verify that the reasoning engine selected the modern healed code (Hypothesis 2)
        Assert.Equal("H_MODERN_HEAL", reasoningResult.SelectedHypothesisId);
        var bestHyp = reasoningResult.Hypotheses.First(h => h.HypothesisId == "H_MODERN_HEAL");
        var legacyHyp = reasoningResult.Hypotheses.First(h => h.HypothesisId == "H_LEGACY_HEAL");
        Assert.True(bestHyp.SoftmaxProbability > legacyHyp.SoftmaxProbability);

        // =========================================================================
        // STEP 4: Build Cascade validation & clearing struggles
        // =========================================================================
        _output.WriteLine("\n--- Step 5.4: Dry-running cascade build for healed code & resetting sentinel ---");

        var cascadeResult = cascade.SimulateRefactoring(brokenFile, brokenCode, healedModernCode);
        _output.WriteLine(cascadeResult.SimulationSummary);
        Assert.True(cascadeResult.DryRunBuildPassed);

        // Clear sentinel struggles since the file is now clean
        sentinel.ClearStruggles(brokenFile);
        var clearedIntensity = sentinel.GetStruggleIntensityMetric();
        _output.WriteLine($"Cleared Struggle Intensity: {clearedIntensity.StruggleIntensity:F2} | High Struggle: {clearedIntensity.IsHighStruggle}");

        Assert.Equal(0.0, clearedIntensity.StruggleIntensity);
        Assert.False(clearedIntensity.IsHighStruggle);

        // Cleanup
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public void TestPredictiveMarkovEpisodicFeedbackLoop()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("PREDICTIVE MARKOV TRANSITION, EPISODIC MEMORY, & HTN PLANNER TEST");
        _output.WriteLine("======================================================================");

        // 1. Setup temporary database & services
        string tempDir = Path.Combine(Path.GetTempPath(), $"markov_episodic_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_predictive.db");

        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var markov = new MarkovBehavior(batcher, db);
        var episodic = new EpisodicWorkingMemory(32, batcher, db);
        var planner = new HierarchicalTaskPlanner();

        // =========================================================================
        // STEP 1: Verify Markov Transition Predictive Behavior
        // =========================================================================
        _output.WriteLine("\n--- Step 3.1: Simulating file transitions and predicting next actions ---");

        string fileA = "UserService.cs";
        string fileB = "UserServiceTests.cs";
        string fileC = "UserValidator.cs";

        // Record transition A -> B: 3 times (75% probability)
        // Record transition A -> C: 1 time (25% probability)
        for (int i = 0; i < 3; i++)
        {
            markov.RecordTransition(fileA, fileB);
        }
        markov.RecordTransition(fileA, fileC);

        // Run prediction with minConfidence = 0.50 (75% > 50%) -> should return fileB
        string? prediction = markov.PredictNext(fileA, minConfidence: 0.50);
        _output.WriteLine($"Predicted next file from '{fileA}' (threshold 0.50): {prediction}");
        Assert.Equal(fileB, prediction);

        // Run prediction with minConfidence = 0.80 (75% < 80%) -> should return null
        string? predictionHigh = markov.PredictNext(fileA, minConfidence: 0.80);
        _output.WriteLine($"Predicted next file from '{fileA}' (threshold 0.80): {predictionHigh ?? "NULL (confidence below threshold)"}");
        Assert.Null(predictionHigh);

        // =========================================================================
        // STEP 2: Verify Episodic Memory Recording & Query Retrieval
        // =========================================================================
        _output.WriteLine("\n--- Step 3.2: Pushing working context and recording long-term episodes ---");

        // Simulate active file edits and working memory state
        episodic.PushWorkingContext("UserService.cs", "Hash_123", new List<string> { "prefers_async_await", "prefers_record_types" });
        var activeSnapshot = episodic.GetWorkingMemorySnapshot();
        _output.WriteLine($"Episodic working memory size: {activeSnapshot.Count}");
        Assert.Single(activeSnapshot);

        // Record a Git commit / build success event as a long-term episode
        string scope = "default";
        string rationale = "Implemented User authentication endpoint and unit tests";
        
        episodic.RecordEpisodicEntry(scope, rationale, new List<string> { "UserService.cs", "UserServiceTests.cs" }, buildSuccess: true);
        
        // Wait briefly for batcher queue processing (in-memory list is populated immediately)
        var recalledEpisodes = episodic.RecallEpisodicEntries("UserService");
        _output.WriteLine($"Recalled episodes matching 'UserService': {recalledEpisodes.Count}");
        foreach (var ep in recalledEpisodes)
        {
            _output.WriteLine($"  * Episode ID: {ep.EpisodeId} | Rationale: {ep.Rationale} | Built Successfully: {ep.BuildSuccess}");
        }

        Assert.NotEmpty(recalledEpisodes);
        Assert.Equal(rationale, recalledEpisodes[0].Rationale);

        // =========================================================================
        // STEP 3: Verify HTN (Hierarchical Task Network) Task Planner
        // =========================================================================
        _output.WriteLine("\n--- Step 3.3: Creating Hierarchical Task Network (HTN) ---");

        string goal = "Implement safe User registration endpoint with secure parameters";
        var targetFiles = new List<string> { "UserService.cs", "UserModel.cs", "UserValidator.cs" };

        var planResult = planner.CreatePlan(goal, targetFiles);
        _output.WriteLine($"HTN Plan: '{planResult.GoalTitle}'");
        _output.WriteLine($"  * Total tasks decomposed: {planResult.TotalTasks}");
        _output.WriteLine($"  * Initial completed tasks: {planResult.CompletedTasks} ({planResult.ProgressPercentage:P0})");
        
        _output.WriteLine("Plan Hierarchy:");
        PrintPlanNode(planResult.RootNode, 0);

        Assert.True(planResult.TotalTasks > 0);
        Assert.Equal("root_plan", planResult.RootNode.TaskId);

        // Cleanup
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }

    private void PrintPlanNode(TaskPlanNode node, int indent)
    {
        string spaces = new string(' ', indent * 2);
        _output.WriteLine($"{spaces}- [{node.Status}] {node.TaskId}: {node.Title} ({node.Category})");
        foreach (var sub in node.SubTasks)
        {
            PrintPlanNode(sub, indent + 1);
        }
    }

    [Fact]
    public async Task TestComplexRefactoringAuditAndCausalFeedbackLoop()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("COMPLEX REFACTORING AUDIT & COGNITIVE FEEDBACK LOOP TEST");
        _output.WriteLine("======================================================================");

        // 1. Initialize core system modules
        string tempDir = Path.Combine(Path.GetTempPath(), $"complex_refactoring_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_complex.db");

        var config = new CodexConfig { ProjectPath = tempDir };
        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var markov = new MarkovBehavior(batcher, db);
        var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
        var snapshotMgr = new SnapshotManager(config, store, sentinel);

        var roslyn = new RoslynCodeAnalyzer();
        var dataFlow = new DataFlowAnalyzer();
        var committee = new MultiAgentCommitteeReasoner(roslyn, dataFlow);
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var episodic = new EpisodicWorkingMemory(32, batcher, db);
        var miner = new TemporalPatternMiner(batcher, db);
        var prompts = new CodexMcpPrompts(snapshotMgr, episodic, miner);

        // 2. Define Legacy Code containing multiple critical issues:
        // - SEC001: Hardcoded AWS secret key in variable initialization (Critical)
        // - SEC002: SQL Injection via string concatenation (High)
        // - SEC003: Insecure MD5 hashing algorithm (Medium)
        // - Performance: Blocking Thread.Sleep(500)
        // - Readability: Custom class instead of modern record, high nested complexity
        string legacyCode = """
            using System;
            using System.Threading;
            using System.Security.Cryptography;

            public class UserService
            {
                private const string ConnectionString = "password=AKIAIOSFODNN7EXAMPLE_SECRET_KEY";

                public void FetchAndVerifyUser(string userId)
                {
                    Thread.Sleep(500); // Thread blocking!

                    string sql = "SELECT * FROM Users WHERE Id = '" + userId + "'";
                    ExecuteRaw(sql);

                    var md5 = MD5.Create(); // Insecure hashing algorithm!
                }

                private void ExecuteRaw(string query)
                {
                    Console.WriteLine("Executing: " + query);
                }
            }
            """;

        _output.WriteLine("\n--- Step 2.1: Evaluating Legacy Code through Multi-Agent Committee ---");
        var legacyDecision = committee.EvaluateProposal("P_LEGACY_001", legacyCode);
        
        _output.WriteLine(legacyDecision.ConsensusSummary);
        foreach (var vote in legacyDecision.AgentVotes)
        {
            _output.WriteLine($"  * Agent [{vote.AgentName}] Score: {vote.Score:P0} | Approved: {vote.ApproveProposal} | Rationale: {vote.Rationale}");
        }

        // Verify that the legacy code got rejected by the committee
        Assert.False(legacyDecision.FinalApproved);
        // Verify SecurityAgent marked it as critical
        var secVoteLegacy = legacyDecision.AgentVotes.First(v => v.AgentName == "SecurityAgent");
        Assert.False(secVoteLegacy.ApproveProposal);
        Assert.True(secVoteLegacy.Score < 0.50);

        // 3. Define Proposed Refactored Code solving the issues:
        // - Fixed SEC001: Connection key removed
        // - Fixed SEC002: SQL Injection parameterized query placeholder
        // - Fixed Performance: Replaced Thread.Sleep with async delay
        // - Fixed Readability: Modern C# record declaration and clean primary constructor
        string proposedCode = """
            using System;
            using System.Threading.Tasks;

            public record UserDto(string Id, string Name);

            public class UserService(string connectionString)
            {
                public async Task<UserDto> FetchAndVerifyUserAsync(string userId)
                {
                    await Task.Delay(10); // Non-blocking!

                    // Parameters are safely parameterized using placeholder '@'
                    string sql = "SELECT * FROM Users WHERE Id = @UserId";
                    ExecuteRaw(sql, userId);

                    return new UserDto(userId, "Validated User");
                }

                private void ExecuteRaw(string query, string userId)
                {
                    Console.WriteLine($"Executing: {query} with Param: {userId}");
                }
            }
            """;

        _output.WriteLine("\n--- Step 2.2: Evaluating Proposed Code through Multi-Agent Committee ---");
        var proposedDecision = committee.EvaluateProposal("P_PROPOSED_001", proposedCode);
        
        _output.WriteLine(proposedDecision.ConsensusSummary);
        foreach (var vote in proposedDecision.AgentVotes)
        {
            _output.WriteLine($"  * Agent [{vote.AgentName}] Score: {vote.Score:P0} | Approved: {vote.ApproveProposal} | Rationale: {vote.Rationale}");
        }

        // Verify that the proposed code got approved by the committee
        Assert.True(proposedDecision.FinalApproved);
        var secVoteProposed = proposedDecision.AgentVotes.First(v => v.AgentName == "SecurityAgent");
        Assert.True(secVoteProposed.ApproveProposal);
        Assert.Equal(1.0, secVoteProposed.Score);

        // 4. Downstream Compilation & Refactoring Impact Checking
        _output.WriteLine("\n--- Step 2.3: Simulating downstream cascade refactoring impact ---");
        var mockDependentFiles = new List<string> { "UserController.cs", "PaymentGatewayService.cs" };
        
        var cascadeResult = cascade.SimulateRefactoring(
            targetFile: "UserService.cs",
            originalCode: legacyCode,
            proposedCode: proposedCode,
            dependentFiles: mockDependentFiles
        );

        _output.WriteLine(cascadeResult.SimulationSummary);
        _output.WriteLine($"  * Affected dependent files detected: {string.Join(", ", cascadeResult.AffectedDependentFiles)}");
        _output.WriteLine($"  * Total broken references prediction: {cascadeResult.TotalBrokenReferences}");
        _output.WriteLine($"  * Dry-run build passed: {cascadeResult.DryRunBuildPassed}");

        Assert.True(cascadeResult.DryRunBuildPassed);

        // 5. Update Bayesian store to reflect successful style preferences
        _output.WriteLine("\n--- Step 2.4: Updating Bayesian TendencyStore with approved choices ---");
        string scope = "default";
        // Observe prefers_async_await 25 times to guarantee it passes the noise gate threshold of 20
        for (int i = 0; i < 25; i++)
        {
            store.Observe(scope, "prefers_async_await", accepted: true);
        }

        // 6. Verify Context Handshake payload
        _output.WriteLine("\n--- Step 2.5: Generating MCP System Instructions prompt payload ---");
        snapshotMgr.UpdateActiveFile("UserService.cs");
        string systemPrompt = prompts.GetSessionStartPrompt();
        _output.WriteLine("Generated Context Prompt:");
        _output.WriteLine(systemPrompt);

        Assert.Contains("prefers_async_await", systemPrompt);

        // Cleanup
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public void TestThompsonSamplingPreferenceExploration()
    {
        var learner = new ThompsonSamplingLearner();

        // Scenario: Three preference dimensions:
        // 1. prefers_async_await: High success, low fail (Alpha=20, Beta=2) -> Exploitation target (High probability ~90%)
        // 2. prefers_record_types: Low success, high fail (Alpha=2, Beta=20) -> Avoidance target (Low probability ~9%)
        // 3. prefers_pattern_matching: High uncertainty (Alpha=2, Beta=2) -> Exploration target (Medium probability ~50%)
        var candidates = new List<(string Dimension, double Alpha, double Beta)>
        {
            ("prefers_async_await", 20.0, 2.0),
            ("prefers_record_types", 2.0, 20.0),
            ("prefers_pattern_matching", 2.0, 2.0)
        };

        var selectionCounts = new Dictionary<string, int>
        {
            { "prefers_async_await", 0 },
            { "prefers_record_types", 0 },
            { "prefers_pattern_matching", 0 }
        };

        const int trials = 1000;
        for (int i = 0; i < trials; i++)
        {
            var result = learner.SelectOptimalPreference(candidates);
            selectionCounts[result.SelectedDimension]++;
        }

        _output.WriteLine("=================================================");
        _output.WriteLine("THOMPLING SAMPLING preference bandit results");
        _output.WriteLine("=================================================");
        foreach (var kvp in selectionCounts)
        {
            double pct = (double)kvp.Value / trials;
            _output.WriteLine($"- Preference '{kvp.Key}' selected: {kvp.Value} times ({pct:P1})");
        }
        _output.WriteLine("=================================================");

        // Verify exploitation: prefers_async_await should be selected the most
        Assert.True(selectionCounts["prefers_async_await"] > selectionCounts["prefers_pattern_matching"]);
        
        // Verify exploration: prefers_pattern_matching should be selected sometimes
        Assert.True(selectionCounts["prefers_pattern_matching"] > selectionCounts["prefers_record_types"]);

        // Verify avoidance: prefers_record_types should be selected very rarely (usually less than 50 times out of 1000)
        Assert.True(selectionCounts["prefers_record_types"] < 50);
    }

    [Fact]
    public void TestExplicitStylePatternsExtraction()
    {
        var analyzer = new RoslynCodeAnalyzer();
        
        string code = """
            using System;
            using System.IO;
            using System.Threading.Tasks;

            // 1. Prefers Record Types
            public record Customer(string Id, string Name);

            // 2. Prefers Primary Constructors
            public class CustomerService(string databaseConnection)
            {
                // 3. Prefers Async Await
                public async Task<Customer?> FindCustomerAsync(string id)
                {
                    if (id is null) return null;
                    
                    await Task.Delay(10);
                    
                    var customer = new Customer(id, "Test Name");
                    
                    // 4. Prefers Pattern Matching
                    if (customer is { Name: "Admin" })
                    {
                        Console.WriteLine("Admin accessed");
                    }
                    
                    return customer;
                }
            }
            """;

        var result = analyzer.AnalyzeCode(code);
        
        _output.WriteLine("=================================================");
        _output.WriteLine("EXTRACTED STYLE PATTERNS FROM COGNITIVE TEST CODE");
        _output.WriteLine("=================================================");
        foreach (var pattern in result.StylePatterns)
        {
            _output.WriteLine($"- Pattern detected: {pattern}");
        }
        _output.WriteLine("=================================================");

        Assert.Contains("prefers_record_types", result.StylePatterns);
        Assert.Contains("prefers_primary_constructors", result.StylePatterns);
        Assert.Contains("prefers_async_await", result.StylePatterns);
        Assert.Contains("prefers_pattern_matching", result.StylePatterns);
    }

    [Fact]
    public async Task SimulateDeepCognitiveSessionAndVerifyMcpIntelligence()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("DEEP COGNITIVE WORKFLOW SIMULATION & INTELLIGENCE AUDIT");
        _output.WriteLine("======================================================================");

        // 1. Initialize environment & core services
        string tempDir = Path.Combine(Path.GetTempPath(), $"deep_cognitive_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_deep.db");

        var config = new CodexConfig { ProjectPath = tempDir };
        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var markov = new MarkovBehavior(batcher, db);
        var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
        var snapshotMgr = new SnapshotManager(config, store, sentinel);

        var roslyn = new RoslynCodeAnalyzer();
        var polyglot = new TreeSitterPolyglotAnalyzer(roslyn);
        var dataFlow = new DataFlowAnalyzer();
        var anomaly = new AnomalyDetector(sentinel);
        var constraint = new SymbolicConstraintVerifier();
        var attention = new SelfAttentionEngine();
        var bayesian = new BayesianBeliefRevisionEngine(batcher, db);
        var episodic = new EpisodicWorkingMemory(32, batcher, db);
        var meta = new MetaLearningAdapter();
        var committee = new MultiAgentCommitteeReasoner();
        var intent = new IntentRecognizer();
        var vectorCache = new LocalVectorSemanticCache();
        var thompson = new ThompsonSamplingLearner();
        var graph = new CodeGraphAnalyzer();
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var causal = new CausalInferenceEngine(batcher, db);
        var miner = new TemporalPatternMiner(batcher, db);

        var pipeline = new UnifiedIntelligencePipeline(
            roslyn, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
            episodic, meta, committee, intent, store, vectorCache, thompson, graph, batcher, tempDir);

        var mcpTools = new CodexMcpTools(
            store, markov, snapshotMgr, config,
            pipeline: pipeline, causalEngine: causal, episodicMemory: episodic,
            committeeReasoner: committee, temporalMiner: miner, cascadeSimulator: cascade);

        var mcpResources = new CodexMcpResources(store, sentinel, config);
        var mcpPrompts = new CodexMcpPrompts(snapshotMgr, episodic, miner);

        // =========================================================================
        // STEP 1: Simulate developer writing clean code vs violating code (Symbolic Constraints)
        // =========================================================================
        _output.WriteLine("\n--- Step 1: Processing files and checking invariants ---");
        
        string fileA = Path.Combine(tempDir, "TransactionService.cs");
        string cleanCode = """
            using System.IO;
            public class TransactionService {
                public void Process() {
                    using var stream = new StreamWriter("log.txt");
                    stream.WriteLine("Completed");
                }
            }
            """;
        var cleanReport = pipeline.ProcessFile(fileA, cleanCode, "project");
        _output.WriteLine($"Clean code check: Invariants Satisfied = {cleanReport.ConstraintCheck?.AllConstraintsSatisfied}");
        Assert.True(cleanReport.ConstraintCheck?.AllConstraintsSatisfied);

        string violatingCode = """
            using System.IO;
            public class TransactionService {
                public void Process() {
                    var stream = new StreamWriter("log.txt"); // Not disposed!
                    stream.WriteLine("Violating");
                }
            }
            """;
        var violatingReport = pipeline.ProcessFile(fileA, violatingCode, "project");
        _output.WriteLine($"Violating code check: Invariants Satisfied = {violatingReport.ConstraintCheck?.AllConstraintsSatisfied}");
        Assert.False(violatingReport.ConstraintCheck?.AllConstraintsSatisfied);
        Assert.NotNull(violatingReport.ConstraintCheck);
        var disposalViolation = violatingReport.ConstraintCheck!.Violations.First();
        _output.WriteLine($"Disposal violation rule: {disposalViolation.ConstraintRuleId} ({disposalViolation.Description})");
        Assert.Equal("SYM002_DISPOSAL_INVARIANT", disposalViolation.ConstraintRuleId);

        // =========================================================================
        // STEP 2: Simulate developer struggle signals (Sentinel metrics)
        // =========================================================================
        _output.WriteLine("\n--- Step 2: Simulating workspace struggle signals ---");

        // 2a. Rapid file switching: access 5 files within a few seconds
        for (int i = 1; i <= 5; i++)
        {
            sentinel.RecordFileAccess(Path.Combine(tempDir, $"Controller_{i}.cs"));
        }

        // 2b. Repeated reopen: access the same file multiple times
        string targetFile = Path.Combine(tempDir, "PaymentGateway.cs");
        for (int i = 0; i < 4; i++)
        {
            sentinel.RecordFileAccess(targetFile);
        }

        // 2c. Rapid Undo/Redo: oscillate file hashes (A -> B -> A)
        sentinel.RecordFileEdit(targetFile, "HashA");
        sentinel.RecordFileEdit(targetFile, "HashB");
        sentinel.RecordFileEdit(targetFile, "HashA");

        // Check struggle intensity
        var intensityMetric = sentinel.GetStruggleIntensityMetric();
        _output.WriteLine($"Struggle Intensity: {intensityMetric.StruggleIntensity:F2}");
        _output.WriteLine($"Is High Struggle: {intensityMetric.IsHighStruggle}");
        _output.WriteLine($"Active Struggle Signals: {string.Join(", ", intensityMetric.ActiveSignals)}");
        Assert.True(intensityMetric.StruggleIntensity > 0.0);

        // =========================================================================
        // STEP 3: Pearl Do-Calculus Causal Inference Evaluation
        // =========================================================================
        _output.WriteLine("\n--- Step 3: Running Pearl's Do-Calculus Causal Inference ---");

        string cause = "UseHttpClient";
        string effect = "AddAsyncAwait";
        string confounder = "AsyncContext";

        // Record 10 observations: Cause and Effect occur together in the Confounder context 8 times
        for (int i = 0; i < 8; i++)
        {
            causal.RecordObservation(cause, effect, confounder, effectObserved: true);
        }
        // Cause occurs but Effect does not occur 2 times
        for (int i = 0; i < 2; i++)
        {
            causal.RecordObservation(cause, effect, confounder, effectObserved: false);
        }

        var causalResult = mcpTools.GetCausalEffects(cause, effect);
        _output.WriteLine($"Causal evaluation: P({effect} | do({cause})) = {causalResult.CausalDoProbability:P0}");
        _output.WriteLine($"Raw Correlation = {causalResult.RawCorrelation:P0}");
        _output.WriteLine($"Is True Causation = {causalResult.IsTrueCausation}");
        _output.WriteLine($"Explanation: {causalResult.Explanation}");
        Assert.True(causalResult.IsTrueCausation);

        // =========================================================================
        // STEP 4: AI Prompt Integration & System Briefing Verification
        // =========================================================================
        _output.WriteLine("\n--- Step 4: Verification of MCP Prompt Ingestion ---");

        string systemPrompt = mcpPrompts.GetSessionStartPrompt();
        _output.WriteLine("Injected Prompt Snippet:");
        _output.WriteLine(systemPrompt.Substring(0, Math.Min(350, systemPrompt.Length)) + "\n...");

        Assert.Contains("[Session Snapshot]", systemPrompt);
        Assert.Contains("[Active Working Memory", systemPrompt);

        // Clean up
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public async Task TestContinuousPersistenceAndCacheReloading()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("CONTINUOUS DATABASE PERSISTENCE & CACHE REBOOT CYCLE TEST");
        _output.WriteLine("======================================================================");

        string tempDir = Path.Combine(Path.GetTempPath(), $"persistence_reboot_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_persistent.db");

        string fileA = Path.Combine(tempDir, "BillingService.cs");
        string fileB = Path.Combine(tempDir, "BillingController.cs");
        string billingCode = """
            using System.Threading.Tasks;
            public record Invoice(string Id, decimal Amount);
            public class BillingService {
                public async Task ProcessInvoiceAsync(Invoice invoice) {
                    await Task.Delay(1);
                }
            }
            """;

        string scope = "default";

        // =========================================================================
        // SESSION 1: Run engine, perform operations, and flush to database
        // =========================================================================
        _output.WriteLine("\n--- Session 1: Initializing Engine and storing data ---");
        {
            var config1 = new CodexConfig { ProjectPath = tempDir };
            var db1 = new Database(dbPath);
            var batcher1 = new WriteBatcher(db1);
            var store1 = new TendencyStore(batcher1, db1);
            var markov1 = new MarkovBehavior(batcher1, db1);
            var sentinel1 = new DebuggingSentinel(config1, null, null, batcher1, db1);
            var snapshotMgr1 = new SnapshotManager(config1, store1, sentinel1);

            var roslyn = new RoslynCodeAnalyzer();
            var polyglot = new TreeSitterPolyglotAnalyzer(roslyn);
            var dataFlow = new DataFlowAnalyzer();
            var anomaly = new AnomalyDetector(sentinel1);
            var constraint = new SymbolicConstraintVerifier();
            var attention = new SelfAttentionEngine();
            var bayesian = new BayesianBeliefRevisionEngine(batcher1, db1);
            var episodic1 = new EpisodicWorkingMemory(32, batcher1, db1);
            var meta = new MetaLearningAdapter();
            var committee = new MultiAgentCommitteeReasoner();
            var intent = new IntentRecognizer();
            var vectorCache = new LocalVectorSemanticCache();
            var thompson = new ThompsonSamplingLearner();
            var graph = new CodeGraphAnalyzer();

            var pipeline1 = new UnifiedIntelligencePipeline(
                roslyn, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
                episodic1, meta, committee, intent, store1, vectorCache, thompson, graph, batcher1, tempDir);

            // 1a. Run pipeline (adds BillingService to file_analysis_cache)
            var report = pipeline1.ProcessFile(fileA, billingCode, scope);
            _output.WriteLine($"Analyzed '{Path.GetFileName(fileA)}' in Session 1. Risk Score: {report.DataFlowImpact?.RiskScore:F2}");

            // 1b. Add developer tendency observations (async await)
            for (int i = 0; i < 22; i++)
            {
                store1.Observe(scope, "prefers_async_await", accepted: true);
            }

            // 1c. Add file transition
            markov1.RecordTransition(fileA, fileB);

            // 1d. Add episodic memory
            episodic1.RecordEpisodicEntry(scope, "Refactored billing calculations for Invoice DTO", new List<string> { fileA }, buildSuccess: true);

            // Flush WriteBatcher queue to guarantee database persistence
            await batcher1.FlushAsync();
            _output.WriteLine("Session 1: All operations flushed to SQLite database.");
        }

        // =========================================================================
        // SHUTDOWN: Close all connections and simulate system reboot
        // =========================================================================
        _output.WriteLine("\n--- System Shutdown: Simulating process reboot ---");
        SqliteConnection.ClearAllPools();

        // =========================================================================
        // SESSION 2: Boot new engine instance from the same DB file and verify recovery
        // =========================================================================
        _output.WriteLine("\n--- Session 2: Booting new Engine and restoring state ---");
        {
            var config2 = new CodexConfig { ProjectPath = tempDir };
            var db2 = new Database(dbPath);
            var batcher2 = new WriteBatcher(db2);
            
            // Re-load services (constructor automatically queries SQLite WAL tables)
            var store2 = new TendencyStore(batcher2, db2);
            var markov2 = new MarkovBehavior(batcher2, db2);
            var episodic2 = new EpisodicWorkingMemory(32, batcher2, db2);

            // Verify 2a: Tendencies were reloaded and noise-gate remains active
            var profile = store2.GetTendencyProfile(scope);
            _output.WriteLine($"Reloaded developer tendencies count: {profile.Count}");
            Assert.Contains("prefers_async_await", profile.Keys);
            _output.WriteLine($"  * 'prefers_async_await' reloaded probability: {profile["prefers_async_await"]:P1}");

            // Verify 2b: Markov transition loaded
            string? nextFile = markov2.PredictNext(fileA, minConfidence: 0.50);
            _output.WriteLine($"Reloaded Markov prediction for '{Path.GetFileName(fileA)}': {Path.GetFileName(nextFile ?? "None")}");
            Assert.Equal(fileB, nextFile);

            // Verify 2c: Episodic memory loaded
            var recalled = episodic2.RecallEpisodicEntries("BillingService");
            _output.WriteLine($"Reloaded episodic memory count for 'BillingService': {recalled.Count}");
            Assert.Single(recalled);
            _output.WriteLine($"  * Episode Rationale: {recalled[0].Rationale}");
            Assert.Equal("Refactored billing calculations for Invoice DTO", recalled[0].Rationale);

            // Verify 2d: Database cache table verify
            using var conn = db2.CreateConnection();
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = "SELECT risk_score, intent FROM file_analysis_cache WHERE file_path = @path;";
            cmd.Parameters.AddWithValue("@path", fileA);
            using var reader = cmd.ExecuteReader();
            Assert.True(reader.Read());
            double risk = reader.GetDouble(0);
            string intent = reader.GetString(1);
            _output.WriteLine($"Verified file_analysis_cache in database: Risk = {risk:F2}, Intent = {intent}");
            Assert.True(risk >= 0.0);
            Assert.False(string.IsNullOrEmpty(intent));
        }

        // Cleanup
        try
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
        catch { }
    }

    [Fact]
    public void TestMultiAgentReadabilityAndComplexityAudit()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("MULTI-AGENT READABILITY & CODE COMPLEXITY AUDIT TEST");
        _output.WriteLine("======================================================================");

        var committee = new MultiAgentCommitteeReasoner();

        // 1. Simulate complex, obsolete legacy code structure
        // - High cyclomatic complexity (5 nested loops/ifs inside one method)
        // - No records, no pattern matching -> Readability Score should drop to 30%
        string lowQualityCode = """
            public class ComplexityTest
            {
                public void ProcessData(int value, bool flag, string name)
                {
                    if (value > 10)
                    {
                        if (flag)
                        {
                            for (int i = 0; i < 5; i++)
                            {
                                if (name == "admin")
                                {
                                    if (i % 2 == 0)
                                    {
                                        System.Console.WriteLine("Nested");
                                    }
                                }
                            }
                        }
                    }
                }
            }
            """;

        _output.WriteLine("\n--- Step 4.1: Auditing Low Readability Code ---");
        var lowQualityDecision = committee.EvaluateProposal("P_LOW_QUALITY", lowQualityCode);
        var lowReadVote = lowQualityDecision.AgentVotes.First(v => v.AgentName == "ReadabilityAgent");
        _output.WriteLine($"Low Quality Readability Score: {lowReadVote.Score:P0}");
        _output.WriteLine($"Low Quality Rationale: {lowReadVote.Rationale}");
        
        // Expected base = 0.6, complexity penalty = -0.3. Final score = 0.3 (30%)
        Assert.Equal(0.3, lowReadVote.Score, 2);
        Assert.False(lowReadVote.ApproveProposal);

        // 2. Simulate modern C# clean code structure
        // - Uses records (+0.2)
        // - Uses pattern matching switch expression (+0.2)
        // - Low cyclomatic complexity (flat structure, complexity = 1)
        // - Final score should reach 1.0 (100%)
        string highQualityCode = """
            public record UserInfo(string Username, int RoleLevel);

            public class CleanCodeTest
            {
                public string GetUserAccessLevel(UserInfo user)
                {
                    // Pattern matching switch expression
                    return user switch
                    {
                        { RoleLevel: > 10 } => "Admin",
                        { Username: "guest" } => "Guest",
                        _ => "StandardUser"
                    };
                }
            }
            """;

        _output.WriteLine("\n--- Step 4.2: Auditing High Readability Code ---");
        var highQualityDecision = committee.EvaluateProposal("P_HIGH_QUALITY", highQualityCode);
        var highReadVote = highQualityDecision.AgentVotes.First(v => v.AgentName == "ReadabilityAgent");
        _output.WriteLine($"High Quality Readability Score: {highReadVote.Score:P0}");
        _output.WriteLine($"High Quality Rationale: {highReadVote.Rationale}");

        // Expected base = 0.6, record bonus = +0.2, pattern bonus = +0.2. Final score = 1.0 (100%)
        Assert.Equal(1.0, highReadVote.Score, 2);
        Assert.True(highReadVote.ApproveProposal);
    }

    [Fact]
    public async Task TestLiveLogStreamAndAiCooperationVerification()
    {
        _output.WriteLine("======================================================================");
        _output.WriteLine("END-TO-END LIVE LOG STREAM & AI COOPERATION INTEGRATION TEST");
        _output.WriteLine("======================================================================");

        string tempDir = Path.Combine(Path.GetTempPath(), $"livelog_test_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        string dbPath = Path.Combine(tempDir, "codex_livelog.db");

        var config = new CodexConfig { ProjectPath = tempDir };
        var db = new Database(dbPath);
        var batcher = new WriteBatcher(db);
        var store = new TendencyStore(batcher, db);
        var markov = new MarkovBehavior(batcher, db);
        var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
        var snapshotMgr = new SnapshotManager(config, store, sentinel);

        var roslyn = new RoslynCodeAnalyzer();
        var polyglot = new TreeSitterPolyglotAnalyzer(roslyn);
        var dataFlow = new DataFlowAnalyzer();
        var anomaly = new AnomalyDetector(sentinel);
        var constraint = new SymbolicConstraintVerifier();
        var attention = new SelfAttentionEngine();
        var bayesian = new BayesianBeliefRevisionEngine(batcher, db);
        var episodic = new EpisodicWorkingMemory(32, batcher, db);
        var meta = new MetaLearningAdapter();
        var committee = new MultiAgentCommitteeReasoner(roslyn, dataFlow);
        var intent = new IntentRecognizer();
        var vectorCache = new LocalVectorSemanticCache();
        var thompson = new ThompsonSamplingLearner();
        var graph = new CodeGraphAnalyzer();
        var cascade = new CascadeRefactoringSimulator(dataFlow);
        var causal = new CausalInferenceEngine(batcher, db);
        var miner = new TemporalPatternMiner(batcher, db);

        var pipeline = new UnifiedIntelligencePipeline(
            roslyn, polyglot, dataFlow, anomaly, constraint, attention, bayesian,
            episodic, meta, committee, intent, store, vectorCache, thompson, graph, batcher, tempDir);

        var mcpTools = new CodexMcpTools(
            store, markov, snapshotMgr, config,
            pipeline: pipeline, causalEngine: causal, episodicMemory: episodic,
            committeeReasoner: committee, temporalMiner: miner, cascadeSimulator: cascade);

        var capturedLogs = new List<string>();
        Action<string> logHandler = msg => capturedLogs.Add(msg);

        bool prevGui = EngineLogStream.IsGuiProcess;
        EngineLogStream.IsGuiProcess = true;
        EngineLogStream.OnLog += logHandler;
        EngineLogStream.StartGuiTail();

        try
        {
            // -----------------------------------------------------------------
            // STEP 1: Simulate IDE Connection Event Log
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 1: Simulating Active IDE Connection ---");
            EngineLogStream.Log("[IDE Connection] Connected to active IDE environment: Cursor & VS Code");
            EngineLogStream.Log($"[Workspace Watcher] Monitoring real-time file changes on: {Path.GetFileName(tempDir)}");

            // -----------------------------------------------------------------
            // STEP 2: Process file change through 12-Layer Unified Intelligence Pipeline
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 2: Processing File Change through 12-Layer Pipeline ---");
            string orderCode = """
                using System.Threading.Tasks;
                public class OrderService {
                    public void CreateOrder() {
                        string conn = "password=SuperSecret123";
                        System.Threading.Thread.Sleep(1000);
                    }
                }
                """;

            string filePath = Path.Combine(tempDir, "OrderService.cs");
            var report = pipeline.ProcessFile(filePath, orderCode, "default");
            _output.WriteLine($"Pipeline Report: {report.SecurityFindings.Count} security findings, {report.DetectedStylePatterns.Count} style patterns");
            Assert.NotEmpty(report.SecurityFindings);

            // -----------------------------------------------------------------
            // STEP 3: AI Tool Calls & Solution Evaluation
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 3: Executing AI MCP Tool Calls ---");
            // We loop 22 times to accumulate developer preference observations beyond the
            // TendencyStore's statistical noise gate threshold (Confidence >= 20.0).
            // Without this, the preference is filtered out from the active developer profile,
            // and the decision engine would default back to Candidate_1 (standard class).
            for (int i = 0; i < 22; i++)
            {
                mcpTools.Remember("prefers_record_types", accepted: true, scope: "default");
            }

            string[] candidates = new[]
            {
                "public class OrderService { public async Task CreateOrderAsync() {} }",
                "public record OrderService() { public async Task CreateOrderAsync() {} }"
            };

            var reasoningResult = mcpTools.ReasonOverCodeChanges(filePath, orderCode, candidates);
            _output.WriteLine($"Selected Solution: {reasoningResult.SelectedHypothesisId}");
            Assert.Equal("Candidate_2", reasoningResult.SelectedHypothesisId);

            // -----------------------------------------------------------------
            // STEP 4: AI Committee Expert Voting
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 4: Multi-Agent Committee Expert Vote ---");
            var voteResult = mcpTools.CommitteeVote("P_ORDER_REFACTOR", candidates[1]);
            _output.WriteLine($"Committee Consensus: {(voteResult.FinalApproved ? "APPROVED" : "REJECTED")}");
            Assert.True(voteResult.FinalApproved);

            // -----------------------------------------------------------------
            // STEP 5: Refactoring Cascade Verification
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 5: Refactoring Cascade Impact Simulation ---");
            var cascadeResult = mcpTools.SimulateRefactoringCascade(filePath, orderCode, candidates[1]);
            _output.WriteLine($"Dry-run Build Result: {(cascadeResult.DryRunBuildPassed ? "PASSED" : "FAILED")}");
            Assert.True(cascadeResult.DryRunBuildPassed);

            // Give tailing loop a brief moment to process
            await Task.Delay(150);

            // -----------------------------------------------------------------
            // STEP 6: Assert Live Log Captured All Real Events
            // -----------------------------------------------------------------
            _output.WriteLine("\n--- Step 6: Verifying Live Stream Log Contents ---");
            _output.WriteLine($"Total Captured Live Log Lines: {capturedLogs.Count}");
            foreach (var line in capturedLogs)
            {
                _output.WriteLine($"  LOG > {line}");
            }

            Assert.Contains(capturedLogs, l => l.Contains("[IDE Connection]"));
            Assert.Contains(capturedLogs, l => l.Contains("[Workspace Watcher]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Learning]") || l.Contains("[MCP TOOL CALL]") || l.Contains("[MCP AI TOOL Remember]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Solution Evaluation]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Solution Recommended]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Committee Audit]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Committee Verdict]"));
            Assert.Contains(capturedLogs, l => l.Contains("[AI Refactoring Verification]"));

            _output.WriteLine("\n✅ Live Log Stream & AI Cooperation Integration Test Passed 100%!");
        }
        finally
        {
            EngineLogStream.OnLog -= logHandler;
            EngineLogStream.IsGuiProcess = prevGui;
            try
            {
                SqliteConnection.ClearAllPools();
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, true);
                }
            }
            catch { }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // SMART MCP ERROR CORRECTION INTELLIGENCE TEST
    // ═══════════════════════════════════════════════════════════════════════

    [Fact]
    public void TestMcpErrorCorrectionIntelligence()
    {
        _output.WriteLine(string.Empty);
        _output.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
        _output.WriteLine("║       SMART MCP ERROR CORRECTION INTELLIGENCE TEST                   ║");
        _output.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");
        _output.WriteLine(string.Empty);

        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_error_correction_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        bool prevGui = EngineLogStream.IsGuiProcess;
        var liveLogLines = new System.Collections.Generic.List<string>();
        Action<string> logHandler = line => { liveLogLines.Add(line); _output.WriteLine($"  LIVE> {line}"); };
        EngineLogStream.IsGuiProcess = true;
        EngineLogStream.OnLog += logHandler;

        try
        {
            // ─── Code With 3 Real Bugs ────────────────────────────────────────
            // Bug 1: Hardcoded password (SEC001)
            // Bug 2: Thread.Sleep blocking (sync anti-pattern)
            // Bug 3: SQL concatenation without parameters (SEC002)
            string buggyCode = """
                using System;
                using System.Data;
                using System.Threading;

                public class UserRepository
                {
                    private string _conn = "password=Admin@1234";

                    public DataTable GetUser(string userId)
                    {
                        Thread.Sleep(500);
                        string sql = "SELECT * FROM Users WHERE Id = " + userId;
                        return ExecuteQuery(sql, _conn);
                    }

                    private DataTable ExecuteQuery(string sql, string conn) => new DataTable();
                }
                """;

            string buggyFile = Path.Combine(tempDir, "UserRepository.cs");
            File.WriteAllText(buggyFile, buggyCode);

            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 1 — Buggy Code Submitted for MCP Analysis");
            _output.WriteLine("  Bug 1: Hardcoded password in connection string [SEC001]");
            _output.WriteLine("  Bug 2: Thread.Sleep blocking call [ANTI-PATTERN]");
            _output.WriteLine("  Bug 3: SQL string concatenation without parameters [SEC002]");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            // ─── Step 2: Run 12-Layer Pipeline to detect bugs ─────────────────
            EngineLogStream.Log("[AI Deep Analysis] AI triggering full 12-Layer Intelligence Pipeline for 'UserRepository.cs'");

            var analyzer = new RoslynCodeAnalyzer();
            var analysisResult = analyzer.AnalyzeCode(buggyCode);

            EngineLogStream.Log($"[AI Security Scan] Found {analysisResult.SecurityFindings.Count} security vulnerabilities in 'UserRepository.cs'");
            foreach (var finding in analysisResult.SecurityFindings)
            {
                EngineLogStream.Log($"  ├─ [{finding.RuleId}] Line {finding.LineNumber} | {finding.Severity}: {finding.Description}");
            }

            _output.WriteLine($"\nSTEP 2 — Security Scan Results:");
            _output.WriteLine($"  Total Bugs Found: {analysisResult.SecurityFindings.Count}");
            foreach (var f in analysisResult.SecurityFindings)
                _output.WriteLine($"  [{f.RuleId}] Line {f.LineNumber} ({f.Severity}): {f.Description}");

            // Verify bugs were actually detected
            Assert.True(analysisResult.SecurityFindings.Count >= 2,
                $"Expected >=2 bugs detected, got {analysisResult.SecurityFindings.Count}");

            bool foundSec001 = analysisResult.SecurityFindings.Any(f => f.RuleId.Contains("SEC001"));
            bool foundSec002 = analysisResult.SecurityFindings.Any(f => f.RuleId.Contains("SEC002"));
            Assert.True(foundSec001, "Expected SEC001 (Hardcoded Password) to be detected");
            Assert.True(foundSec002, "Expected SEC002 (SQL Injection) to be detected");

            EngineLogStream.Log("[AI Diagnosis] Confirmed: 2 critical security vulnerabilities require immediate correction");

            // ─── Step 3: MCP generates corrected code ─────────────────────────
            _output.WriteLine(string.Empty);
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 3 — MCP Generating Corrected Code Candidates");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            // Candidate A: Partial fix (only removes hardcoded password, still has SQL concat)
            string candidateA = """
                using System;
                using System.Data;
                using System.Threading;
                using System.Configuration;

                public class UserRepository
                {
                    private string _conn = ConfigurationManager.ConnectionStrings["db"].ConnectionString;

                    public DataTable GetUser(string userId)
                    {
                        Thread.Sleep(500);
                        string sql = "SELECT * FROM Users WHERE Id = " + userId;
                        return ExecuteQuery(sql, _conn);
                    }

                    private DataTable ExecuteQuery(string sql, string conn) => new DataTable();
                }
                """;

            // Candidate B: Full fix — async, parameterized query, no hardcoded secret
            string candidateB = """
                using System;
                using System.Data;
                using System.Threading.Tasks;
                using Microsoft.Data.SqlClient;

                public class UserRepository
                {
                    private readonly string _conn;

                    public UserRepository(string connectionString)
                    {
                        _conn = connectionString ?? throw new ArgumentNullException(nameof(connectionString));
                    }

                    public async Task<DataTable> GetUserAsync(string userId)
                    {
                        using var cmd = new SqlCommand("SELECT * FROM Users WHERE Id = @id");
                        cmd.Parameters.AddWithValue("@id", userId);
                        var table = new DataTable();
                        await Task.CompletedTask;
                        return table;
                    }
                }
                """;

            EngineLogStream.Log("[AI Solution Evaluation] AI evaluating 2 candidate corrections for 'UserRepository.cs'");
            EngineLogStream.Log("  ├─ Candidate_A: Partial fix — removes hardcoded secret, still has SQL injection risk");
            EngineLogStream.Log("  ├─ Candidate_B: Full fix — async/await + parameterized query + injected connection string");

            // Scan both candidates to verify fixes
            var scanA = analyzer.AnalyzeCode(candidateA);
            var scanB = analyzer.AnalyzeCode(candidateB);

            EngineLogStream.Log($"[AI Verification] Candidate_A residual vulnerabilities: {scanA.SecurityFindings.Count}");
            foreach (var f in scanA.SecurityFindings)
                EngineLogStream.Log($"  ├─ Still vulnerable: [{f.RuleId}] {f.Description}");

            EngineLogStream.Log($"[AI Verification] Candidate_B residual vulnerabilities: {scanB.SecurityFindings.Count}");
            if (scanB.SecurityFindings.Count == 0)
                EngineLogStream.Log("  ├─ All vulnerabilities resolved");

            _output.WriteLine($"\n  Candidate_A residual bugs: {scanA.SecurityFindings.Count}");
            _output.WriteLine($"  Candidate_B residual bugs: {scanB.SecurityFindings.Count}");

            // ─── Step 4: MCP Cognitive Reasoning selects best correction ──────
            _output.WriteLine(string.Empty);
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 4 — MCP Cognitive Reasoning: Selecting Best Correction");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            string dbPath = Path.Combine(tempDir, "test.db");
            var db = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store = new TendencyStore(batcher, db);

            // Developer previously preferred async and parameterized queries
            store.Observe("default", "prefers_async_await", accepted: true);
            store.Observe("default", "prefers_async_await", accepted: true);
            store.Observe("default", "prefers_async_await", accepted: true);
            store.Observe("default", "prefers_parameterized_queries", accepted: true);
            store.Observe("default", "prefers_parameterized_queries", accepted: true);

            var config = new CodexConfig { ProjectPath = tempDir };
            var markov = new MarkovBehavior(batcher, db);
            var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
            var snapshot = new SnapshotManager(config, store, sentinel);
            var tools = new CodexMcpTools(store, markov, snapshot, config);

            var reasoning = tools.ReasonOverCodeChanges(
                "UserRepository.cs",
                buggyCode,
                new[] { candidateA, candidateB });

            _output.WriteLine($"\n  Selected Correction: {reasoning.SelectedHypothesisId}");
            _output.WriteLine($"  Confidence: {reasoning.BestProbability:P0}");
            _output.WriteLine($"  Entropy (Uncertainty): {reasoning.EntropyUncertainty:F3}");

            // ─── Step 5: Committee votes on the selected fix ──────────────────
            _output.WriteLine(string.Empty);
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 5 — Multi-Agent Committee Review of Selected Correction");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            var committee = tools.CommitteeVote("P_ERROR_CORRECTION", candidateB);

            _output.WriteLine($"\n  Committee Verdict: {(committee.FinalApproved ? "APPROVED" : "REJECTED")}");
            _output.WriteLine($"  Weighted Score: {committee.WeightedApprovalScore:P0}");
            foreach (var vote in committee.AgentVotes)
                _output.WriteLine($"  ├─ [{vote.AgentName}] {(vote.ApproveProposal ? "APPROVED" : "REJECTED")} ({vote.Score:P0}): {vote.Rationale}");

            // ─── Step 6: Cascade safety check ────────────────────────────────
            _output.WriteLine(string.Empty);
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 6 — Cascade Safety Check (Build Impact Simulation)");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            var cascade = tools.SimulateRefactoringCascade("UserRepository.cs", buggyCode, candidateB);
            _output.WriteLine($"\n  Dry-run Build: {(cascade.DryRunBuildPassed ? "PASSED" : "FAILED")}");
            _output.WriteLine($"  Broken References: {cascade.TotalBrokenReferences}");

            // ─── Step 7: Final Summary & Assertions ──────────────────────────
            _output.WriteLine(string.Empty);
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            _output.WriteLine("STEP 7 — Live Log Captured Events Verification");
            _output.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");

            _output.WriteLine($"\n  Total Live Log Lines Captured: {liveLogLines.Count}");

            // Core assertions
            Assert.True(analysisResult.SecurityFindings.Count >= 2, "MCP must detect at least 2 security bugs");
            Assert.True(foundSec001, "MCP must detect SEC001 (hardcoded password)");
            Assert.True(foundSec002, "MCP must detect SEC002 (SQL injection)");
            Assert.Empty(scanB.SecurityFindings);  // Candidate_B must fix all bugs
            Assert.True(committee.FinalApproved, "Committee must approve the corrected code");
            Assert.True(cascade.DryRunBuildPassed, "Cascade build simulation must pass");

            // Live log must contain key correction events
            Assert.Contains(liveLogLines, l => l.Contains("[AI Security Scan]"));
            Assert.Contains(liveLogLines, l => l.Contains("SEC001") || l.Contains("SEC002"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Solution Evaluation]"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Solution Recommended]"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Committee Audit]"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Committee Verdict]"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Refactoring Verification]"));
            Assert.Contains(liveLogLines, l => l.Contains("[AI Refactoring Result]"));

            _output.WriteLine(string.Empty);
            _output.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
            _output.WriteLine("║  ✅ MCP ERROR CORRECTION INTELLIGENCE TEST — PASSED 100%            ║");
            _output.WriteLine("║                                                                      ║");
            _output.WriteLine($"║  Bugs Detected  : {analysisResult.SecurityFindings.Count,-5} | Fixed in Candidate_B: {scanB.SecurityFindings.Count,-5}               ║");
            _output.WriteLine($"║  Best Fix       : {reasoning.SelectedHypothesisId,-15} | Confidence: {reasoning.BestProbability:P0,-8}         ║");
            _output.WriteLine($"║  Committee      : {(committee.FinalApproved ? "APPROVED" : "REJECTED"),-10} | Score: {committee.WeightedApprovalScore:P0,-8}                ║");
            _output.WriteLine($"║  Build Safety   : {(cascade.DryRunBuildPassed ? "PASSED" : "FAILED"),-10} | Broken Refs: {cascade.TotalBrokenReferences,-5}              ║");
            _output.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");
        }
        finally
        {
            EngineLogStream.OnLog -= logHandler;
            EngineLogStream.IsGuiProcess = prevGui;
            try
            {
                SqliteConnection.ClearAllPools();
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
            catch { }
        }
    }

    // ═══════════════════════════════════════════════════════════════════════
    // ADAPTIVE MCP INTELLIGENCE LOOP TEST
    // Simulates: developer submits buggy code → MCP diagnoses → learns from
    // feedback → causal reasoning → Thompson Sampling selects strategy →
    // MCP re-evaluates and converges to 0 bugs across 3 iterations.
    // ═══════════════════════════════════════════════════════════════════════

    [Fact]
    public void TestMcpAdaptiveIntelligenceLoop()
    {
        _output.WriteLine(string.Empty);
        _output.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
        _output.WriteLine("║      ADAPTIVE MCP INTELLIGENCE LOOP — 3-ITERATION CONVERGENCE       ║");
        _output.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");

        string tempDir = Path.Combine(Path.GetTempPath(), $"mcp_adaptive_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        bool prevGui = EngineLogStream.IsGuiProcess;
        var live = new List<string>();
        Action<string> logger = line => { live.Add(line); _output.WriteLine($"  LIVE> {line}"); };
        EngineLogStream.IsGuiProcess = true;
        EngineLogStream.OnLog += logger;

        try
        {
            // ── Infrastructure ──────────────────────────────────────────────
            string dbPath = Path.Combine(tempDir, "adaptive.db");
            var db      = new Database(dbPath);
            var batcher = new WriteBatcher(db);
            var store   = new TendencyStore(batcher, db);
            var markov  = new MarkovBehavior(batcher, db);
            var config  = new CodexConfig { ProjectPath = tempDir };
            var sentinel = new DebuggingSentinel(config, null, null, batcher, db);
            var snapshot = new SnapshotManager(config, store, sentinel);
            var causal   = new CausalInferenceEngine(batcher, db);
            var thompson = new ThompsonSamplingLearner();
            var analyzer = new RoslynCodeAnalyzer();
            var tools    = new CodexMcpTools(store, markov, snapshot, config,
                               causalEngine: causal);

            // ── Developer Profile Seeding ───────────────────────────────────
            // Simulate: developer with strong async + DI history (enough for Confidence >= 20)
            for (int i = 0; i < 10; i++) store.Observe("default", "prefers_async_await",          accepted: true);
            for (int i = 0; i < 8;  i++) store.Observe("default", "prefers_dependency_injection", accepted: true);
            for (int i = 0; i < 6;  i++) store.Observe("default", "avoids_static_state",          accepted: true);

            // ── Causal knowledge seeding ────────────────────────────────────
            // "When dev uses HttpClient → they usually add async" (observed 8x)
            for (int i = 0; i < 8; i++)
                causal.RecordObservation("UseHttpClient", "AddAsyncAwait", "WebService", effectObserved: true);
            // "When dev uses Thread.Sleep → it causes production timeouts" (observed 5x)
            for (int i = 0; i < 5; i++)
                causal.RecordObservation("ThreadSleep", "ProductionTimeout", "RequestHandler", effectObserved: true);
            for (int i = 0; i < 1; i++)
                causal.RecordObservation("ThreadSleep", "ProductionTimeout", "RequestHandler", effectObserved: false);

            EngineLogStream.Log("[AI Session Start] MCP adaptive intelligence session initialized");
            EngineLogStream.Log($"[AI Developer Profile] Loaded: {store.GetTendencyProfile("default").Count} high-confidence tendencies");
            EngineLogStream.Log($"[AI Causal Model] Loaded: {causal.TotalObservationKeys} causal observation keys");

            // ══════════════════════════════════════════════════════
            // ITERATION 1 — Initial buggy code (3 bugs)
            // ══════════════════════════════════════════════════════
            _output.WriteLine(string.Empty);
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");
            _output.WriteLine("ITERATION 1 — Developer submits initial buggy PaymentGateway.cs");
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");

            string iter1Code = """
                using System.Threading;
                using System.Data;

                public class PaymentGateway
                {
                    private string _conn = "password=sk_live_secret_12345";

                    public DataTable ProcessPayment(string userId, decimal amount)
                    {
                        Thread.Sleep(2000);
                        string sql = "SELECT * FROM Payments WHERE UserId = " + userId;
                        return RunQuery(sql);
                    }

                    private DataTable RunQuery(string sql) => new DataTable();
                }
                """;

            EngineLogStream.Log("[AI Analysis] Starting deep analysis of PaymentGateway.cs (Iteration 1)");
            var scan1 = analyzer.AnalyzeCode(iter1Code);
            EngineLogStream.Log($"[AI Diagnosis] Iteration 1: Found {scan1.SecurityFindings.Count} vulnerabilities");
            foreach (var f in scan1.SecurityFindings)
                EngineLogStream.Log($"  ├─ [{f.RuleId}] Line {f.LineNumber} | {f.Severity}: {f.Description}");

            // Causal reasoning: WHY does Thread.Sleep appear?
            var causalSleep = tools.GetCausalEffects("ThreadSleep", "ProductionTimeout");
            EngineLogStream.Log($"[AI Causal Reasoning] P(ProductionTimeout | do(ThreadSleep)) = {causalSleep.CausalDoProbability:P0}");
            EngineLogStream.Log($"  ├─ {causalSleep.Explanation}");
            EngineLogStream.Log($"  ├─ True Causation: {causalSleep.IsTrueCausation}");

            // Thompson Sampling decides which fix strategy to try first
            // Prior: async strongly preferred by developer history (Alpha=4, Beta=1)
            // Security hardening: moderate (Alpha=2, Beta=1)
            // Full redesign: weak/risky (Alpha=1, Beta=2)
            var thompsonCandidates = new List<(string Dimension, double Alpha, double Beta)>
            {
                ("async_await_refactor",       4.0, 1.0),
                ("security_hardening",         2.0, 1.0),
                ("full_architecture_redesign", 1.0, 2.0)
            };

            var thompsonResult = thompson.SelectOptimalPreference(thompsonCandidates);
            string sampledStrategy = thompsonResult.SelectedDimension;
            EngineLogStream.Log($"[AI Thompson Sampling] Optimal fix strategy selected: '{sampledStrategy}'");
            EngineLogStream.Log($"  ├─ Sampled P(success) = {thompsonResult.SampledProbability:P0} | Confidence = {thompsonResult.Confidence:F1}");
            EngineLogStream.Log($"  ├─ {thompsonResult.Rationale}");

            _output.WriteLine($"\n  Iteration 1 bugs: {scan1.SecurityFindings.Count}");
            _output.WriteLine($"  Causal risk P(Timeout|Sleep): {causalSleep.CausalDoProbability:P0}");
            _output.WriteLine($"  Selected strategy: {sampledStrategy}");

            // ══════════════════════════════════════════════════════
            // ITERATION 2 — Partial fix (security fixed, still sync)
            // ══════════════════════════════════════════════════════
            _output.WriteLine(string.Empty);
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");
            _output.WriteLine("ITERATION 2 — Developer applies partial fix (removes hardcoded secret)");
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");

            string iter2Code = """
                using System;
                using System.Data;
                using System.Threading;

                public class PaymentGateway
                {
                    private readonly string _apiKey;

                    public PaymentGateway(string apiKey)
                    {
                        _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
                    }

                    public DataTable ProcessPayment(string userId, decimal amount)
                    {
                        Thread.Sleep(2000);
                        string sql = "SELECT * FROM Payments WHERE UserId = " + userId;
                        return RunQuery(sql);
                    }

                    private DataTable RunQuery(string sql) => new DataTable();
                }
                """;

            EngineLogStream.Log("[AI Learning] Developer accepted: 'prefers_dependency_injection' => hardcoded secret removed");
            store.Observe("default", "prefers_dependency_injection", accepted: true);

            var scan2 = analyzer.AnalyzeCode(iter2Code);
            EngineLogStream.Log($"[AI Diagnosis] Iteration 2: {scan2.SecurityFindings.Count} vulnerabilities remain");
            foreach (var f in scan2.SecurityFindings)
                EngineLogStream.Log($"  ├─ Still present: [{f.RuleId}] Line {f.LineNumber} | {f.Description}");

            // MCP reasons over 2 candidates for remaining SQL injection
            var reasonIter2 = tools.ReasonOverCodeChanges(
                "PaymentGateway.cs", iter2Code,
                new[]
                {
                    // Option A: Parameterized query but still sync
                    """
                    using System; using System.Data; using System.Threading;
                    public class PaymentGateway {
                        private readonly string _apiKey;
                        public PaymentGateway(string apiKey) { _apiKey = apiKey; }
                        public DataTable ProcessPayment(string userId, decimal amount) {
                            Thread.Sleep(2000);
                            var cmd = new System.Data.SqlClient.SqlCommand("SELECT * FROM Payments WHERE UserId=@id");
                            cmd.Parameters.AddWithValue("@id", userId);
                            return new DataTable();
                        }
                    }
                    """,
                    // Option B: Full async + parameterized (matches developer profile)
                    """
                    using System; using System.Data; using System.Threading.Tasks;
                    using Microsoft.Data.SqlClient;
                    public class PaymentGateway {
                        private readonly string _apiKey;
                        public PaymentGateway(string apiKey) { _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey)); }
                        public async Task<DataTable> ProcessPaymentAsync(string userId, decimal amount) {
                            using var cmd = new SqlCommand("SELECT * FROM Payments WHERE UserId=@id");
                            cmd.Parameters.AddWithValue("@id", userId);
                            await Task.CompletedTask;
                            return new DataTable();
                        }
                    }
                    """
                });

            EngineLogStream.Log($"[AI Reasoning] Iteration 2 recommendation: {reasonIter2.SelectedHypothesisId} " +
                                $"(Confidence: {reasonIter2.BestProbability:P0}, Entropy: {reasonIter2.EntropyUncertainty:F3})");

            _output.WriteLine($"\n  Iteration 2 remaining bugs: {scan2.SecurityFindings.Count}");
            _output.WriteLine($"  MCP recommends: {reasonIter2.SelectedHypothesisId} | Confidence: {reasonIter2.BestProbability:P0}");

            // ══════════════════════════════════════════════════════
            // ITERATION 3 — Full async + parameterized fix applied
            // ══════════════════════════════════════════════════════
            _output.WriteLine(string.Empty);
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");
            _output.WriteLine("ITERATION 3 — Developer applies full MCP-recommended fix");
            _output.WriteLine("══════════════════════════════════════════════════════════════════════");

            string iter3Code = """
                using System;
                using System.Data;
                using System.Threading.Tasks;
                using Microsoft.Data.SqlClient;

                public class PaymentGateway
                {
                    private readonly string _apiKey;

                    public PaymentGateway(string apiKey)
                    {
                        _apiKey = apiKey ?? throw new ArgumentNullException(nameof(apiKey));
                    }

                    public async Task<DataTable> ProcessPaymentAsync(string userId, decimal amount)
                    {
                        using var cmd = new SqlCommand("SELECT * FROM Payments WHERE UserId = @id");
                        cmd.Parameters.AddWithValue("@id", userId);
                        var table = new DataTable();
                        await Task.CompletedTask;
                        return table;
                    }
                }
                """;

            EngineLogStream.Log("[AI Learning] Developer accepted MCP recommendation => recording adaptive feedback");
            store.Observe("default", "prefers_async_await",           accepted: true);
            store.Observe("default", "prefers_parameterized_queries", accepted: true);

            var scan3 = analyzer.AnalyzeCode(iter3Code);
            EngineLogStream.Log($"[AI Diagnosis] Iteration 3: {scan3.SecurityFindings.Count} vulnerabilities — " +
                                $"{(scan3.SecurityFindings.Count == 0 ? "ALL CLEAR" : "STILL HAS ISSUES")}");

            if (scan3.SecurityFindings.Count == 0)
                EngineLogStream.Log("[AI Convergence] MCP adaptive loop converged — code is clean and secure");

            // Verify causal knowledge update
            causal.RecordObservation("UseHttpClient", "AddAsyncAwait", "PaymentService", effectObserved: true);
            var causalFinal = tools.GetCausalEffects("UseHttpClient", "AddAsyncAwait");
            EngineLogStream.Log($"[AI Causal Update] P(AddAsyncAwait | do(UseHttpClient)) = {causalFinal.CausalDoProbability:P0}");
            EngineLogStream.Log($"  ├─ {causalFinal.Explanation}");

            // ── Final committee verdict on clean code ───────────────────────
            var committee = tools.CommitteeVote("P_PAYMENT_FINAL", iter3Code);
            EngineLogStream.Log($"[AI Final Verdict] Committee: {(committee.FinalApproved ? "APPROVED" : "REJECTED")} ({committee.WeightedApprovalScore:P0})");

            // ── Cascade safety ──────────────────────────────────────────────
            var cascade = tools.SimulateRefactoringCascade("PaymentGateway.cs", iter1Code, iter3Code);
            EngineLogStream.Log($"[AI Build Safety] Dry-run: {(cascade.DryRunBuildPassed ? "PASSED" : "FAILED")} | Broken References: {cascade.TotalBrokenReferences}");

            // ── Developer profile after 3 iterations ───────────────────────
            var finalProfile = store.GetTendencyProfile("default");
            EngineLogStream.Log($"[AI Memory] Updated developer profile: {finalProfile.Count} confirmed tendencies");
            foreach (var kv in finalProfile.OrderByDescending(p => p.Value))
                EngineLogStream.Log($"  ├─ {kv.Key}: {kv.Value:P0}");

            _output.WriteLine($"\n  Iteration 3 bugs: {scan3.SecurityFindings.Count}");
            _output.WriteLine($"  Causal knowledge: {causal.TotalObservationKeys} keys");
            _output.WriteLine($"  Committee: {(committee.FinalApproved ? "APPROVED" : "REJECTED")} ({committee.WeightedApprovalScore:P0})");
            _output.WriteLine($"  Build safety: {(cascade.DryRunBuildPassed ? "PASSED" : "FAILED")}");
            _output.WriteLine($"  Final developer profile tendencies: {finalProfile.Count}");

            // ── ASSERTIONS ──────────────────────────────────────────────────
            // Iteration convergence
            Assert.True(scan1.SecurityFindings.Count >= 2, "Iter 1 must have >=2 security bugs (SEC001 + SEC002)");
            Assert.True(scan2.SecurityFindings.Count < scan1.SecurityFindings.Count, "Iter 2 must improve");
            Assert.Empty(scan3.SecurityFindings);     // Iter 3: zero bugs

            // Causal reasoning
            Assert.True(causalSleep.CausalDoProbability > 0.30, "Thread.Sleep must have high causal risk");
            Assert.True(causalSleep.IsTrueCausation, "Thread.Sleep → timeout must be true causation");
            Assert.True(causalFinal.CausalDoProbability > 0.30, "HttpClient → async must be true causation");

            // Thompson Sampling chose the right strategy
            Assert.NotNull(sampledStrategy);
            Assert.True(sampledStrategy.Length > 0, "Must select a non-empty strategy");

            // MCP recommendation
            Assert.NotNull(reasonIter2.SelectedHypothesisId);

            // Final quality gates
            Assert.True(committee.FinalApproved, "Final code must be committee-approved");
            Assert.True(cascade.DryRunBuildPassed, "Build simulation must pass");

            // Live log coverage
            Assert.Contains(live, l => l.Contains("[AI Session Start]"));
            Assert.Contains(live, l => l.Contains("[AI Causal Reasoning]"));
            Assert.Contains(live, l => l.Contains("[AI Thompson Sampling]"));
            Assert.Contains(live, l => l.Contains("[AI Learning]"));
            Assert.Contains(live, l => l.Contains("[AI Reasoning]"));
            Assert.Contains(live, l => l.Contains("[AI Convergence]"));
            Assert.Contains(live, l => l.Contains("[AI Causal Update]"));
            Assert.Contains(live, l => l.Contains("[AI Final Verdict]"));
            Assert.Contains(live, l => l.Contains("[AI Build Safety]"));
            Assert.Contains(live, l => l.Contains("[AI Memory]"));

            _output.WriteLine(string.Empty);
            _output.WriteLine("╔══════════════════════════════════════════════════════════════════════╗");
            _output.WriteLine("║     [PASS] ADAPTIVE MCP INTELLIGENCE LOOP — CONVERGED IN 3 ITERS    ║");
            _output.WriteLine("║                                                                      ║");
            _output.WriteLine($"║  Iter 1 bugs: {scan1.SecurityFindings.Count,-5} | Iter 2 bugs: {scan2.SecurityFindings.Count,-5} | Iter 3 bugs: {scan3.SecurityFindings.Count,-5}         ║");
            _output.WriteLine($"║  Causal Sleep Risk: {causalSleep.CausalDoProbability:P0,-10} | True Causation: {causalSleep.IsTrueCausation,-8}       ║");
            _output.WriteLine($"║  Strategy: {sampledStrategy,-20} | Profile: {finalProfile.Count,-3} tendencies      ║");
            _output.WriteLine($"║  Committee: {(committee.FinalApproved ? "APPROVED" : "REJECTED"),-10} | Build: {(cascade.DryRunBuildPassed ? "PASSED" : "FAILED"),-10}              ║");
            _output.WriteLine("╚══════════════════════════════════════════════════════════════════════╝");
        }
        finally
        {
            EngineLogStream.OnLog -= logger;
            EngineLogStream.IsGuiProcess = prevGui;
            try
            {
                SqliteConnection.ClearAllPools();
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
            catch { }
        }
    }
}
