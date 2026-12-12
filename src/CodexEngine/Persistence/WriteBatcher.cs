using System.IO;
using System.Linq;
using System.Threading.Channels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodexEngine.Persistence;

/// <summary>
/// Asynchronous BackgroundService batching ALL SQLite writes via an in-memory Channel.
/// Handles all 9 table types in a single flush transaction per batch.
/// Design rationale: Single-reader Channel with single transaction batching minimises disk I/O and prevents database contention.
/// </summary>
public class WriteBatcher : BackgroundService
{
    private readonly Database _database;
    private readonly ILogger<WriteBatcher>? _logger;
    private readonly Channel<WriteOp> _channel;
    private readonly SemaphoreSlim _flushLock = new(1, 1);

    public WriteBatcher(Database database, ILogger<WriteBatcher>? logger = null)
    {
        _database = database ?? throw new ArgumentNullException(nameof(database));
        _logger = logger;
        
        var options = new BoundedChannelOptions(1000)
        {
            SingleReader = false,
            FullMode = BoundedChannelFullMode.Wait
        };
        _channel = Channel.CreateBounded<WriteOp>(options);

        // Register process exit handler to flush remaining channel ops synchronously on abrupt termination
        AppDomain.CurrentDomain.ProcessExit += (sender, args) => FlushSynchronous();
    }

    /// <summary>Synchronously flushes all queued operations during emergency process exit.</summary>
    public void FlushSynchronous()
    {
        bool lockTaken = false;
        try
        {
            lockTaken = _flushLock.Wait(TimeSpan.FromSeconds(5));
            var batch = new List<WriteOp>();
            DrainChannelToBatch(batch, int.MaxValue);
            if (batch.Count > 0)
            {
                Task.Run(async () => await FlushBatchAsync(batch, CancellationToken.None).ConfigureAwait(false)).GetAwaiter().GetResult();
            }
        }
        catch (Exception ex)
        {
            _logger?.LogError(ex, "Emergency synchronous database flush failed.");
        }
        finally
        {
            if (lockTaken) _flushLock.Release();
        }
    }

    /// <summary>Enqueues a WriteOp operation for asynchronous batch writing.</summary>
    public void Enqueue(WriteOp op)
    {
        if (op is null) return;
        if (!_channel.Writer.TryWrite(op))
        {
            _logger?.LogWarning("Write queue full. Dropping operation to emergency log: {Op}", op);
            LogEmergency(op);
        }
    }

    private void LogEmergency(WriteOp op)
    {
        try
        {
            string fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "failed_db_writes.log");
            File.AppendAllText(fallbackPath, $"[{DateTime.UtcNow:o}][QUEUE_FULL] {op}\n");
        }
        catch { }
    }

    /// <summary>Manually flushes all currently queued operations to SQLite.</summary>
    public async Task FlushAsync(CancellationToken cancellationToken = default)
    {
        await _flushLock.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var batch = new List<WriteOp>();
            DrainChannelToBatch(batch, int.MaxValue);
            if (batch.Count > 0)
                await FlushBatchAsync(batch, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _flushLock.Release();
        }
    }

    /// <summary>Guarantees that all remaining queued database writes are flushed to disk on graceful shutdown.</summary>
    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        await base.StopAsync(cancellationToken).ConfigureAwait(false);
        await FlushAsync(cancellationToken).ConfigureAwait(false);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var batch = new List<WriteOp>();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await _channel.Reader.WaitToReadAsync(stoppingToken).ConfigureAwait(false))
                {
                    await _flushLock.WaitAsync(stoppingToken).ConfigureAwait(false);
                    try
                    {
                        batch.Clear();
                        DrainChannelToBatch(batch, 200);
                        if (batch.Count > 0)
                            await FlushBatchAsync(batch, stoppingToken).ConfigureAwait(false);
                    }
                    finally
                    {
                        _flushLock.Release();
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error in WriteBatcher execution loop.");
                await Task.Delay(500, stoppingToken).ConfigureAwait(false);
            }
        }

        // Final flush on shutdown — guarantee nothing is lost
        await FlushAsync(CancellationToken.None).ConfigureAwait(false);
    }

    private void DrainChannelToBatch(List<WriteOp> batch, int maxCount)
    {
        while (batch.Count < maxCount && _channel.Reader.TryRead(out var op))
            batch.Add(op);
    }

    private async Task FlushBatchAsync(List<WriteOp> batch, CancellationToken cancellationToken)
    {
        if (batch.Count == 0) return;

        int retryCount = 0;
        bool success = false;

        while (retryCount < 3 && !success)
        {
            try
            {
                using var connection = _database.CreateConnection();
                await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
                using var transaction = connection.BeginTransaction();

            foreach (var op in batch)
            {
                switch (op)
                {
                    // ── tendencies ──────────────────────────────────────────
                    case UpsertTendencyOp upsert:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO tendencies (scope, dimension, alpha, beta, last_seen)
                            VALUES (@scope, @dimension, @alpha, @beta, @last_seen)
                            ON CONFLICT(scope, dimension) DO UPDATE SET
                                alpha     = excluded.alpha,
                                beta      = excluded.beta,
                                last_seen = excluded.last_seen;",
                            ("@scope",      upsert.Scope),
                            ("@dimension",  upsert.Dimension),
                            ("@alpha",      upsert.Alpha),
                            ("@beta",       upsert.Beta),
                            ("@last_seen",  upsert.LastSeen.ToString("o")));
                        break;

                    // ── markov_transitions ───────────────────────────────────
                    case RecordTransitionOp transition:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO markov_transitions (from_file, to_file, transition_count, last_seen)
                            VALUES (@from_file, @to_file, 1, @last_seen)
                            ON CONFLICT(from_file, to_file) DO UPDATE SET
                                transition_count = transition_count + 1,
                                last_seen        = excluded.last_seen;",
                            ("@from_file", transition.FromFile),
                            ("@to_file",   transition.ToFile),
                            ("@last_seen", DateTime.UtcNow.ToString("o")));
                        break;

                    // ── git_sessions ─────────────────────────────────────────
                    case RecordGitSessionOp gitSession:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO git_sessions (developer, started_at, committed_at)
                            VALUES (@developer, @started_at, @committed_at)
                            ON CONFLICT(developer, started_at) DO UPDATE SET
                                committed_at = excluded.committed_at;",
                            ("@developer",    gitSession.Developer),
                            ("@started_at",   gitSession.StartedAt.ToString("o")),
                            ("@committed_at", gitSession.CommittedAt.ToString("o")));
                        break;

                    // ── episodic_episodes ────────────────────────────────────
                    case RecordEpisodicEpisodeOp episode:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT OR IGNORE INTO episodic_episodes
                                (episode_id, scope, rationale, changed_files, build_success, recorded_at)
                            VALUES (@episode_id, @scope, @rationale, @changed_files, @build_success, @recorded_at);",
                            ("@episode_id",    episode.EpisodeId),
                            ("@scope",         episode.Scope),
                            ("@rationale",     episode.Rationale),
                            ("@changed_files", episode.ChangedFilesJson),
                            ("@build_success", episode.BuildSuccess ? 1 : 0),
                            ("@recorded_at",   episode.RecordedAt.ToString("o")));
                        break;

                    // ── causal_observations ───────────────────────────────────
                    case UpsertCausalObservationOp causal:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO causal_observations
                                (cause, effect, confounder, obs_count, co_occurred, last_seen)
                            VALUES (@cause, @effect, @confounder, @obs_count, @co_occurred, @last_seen)
                            ON CONFLICT(cause, effect, confounder) DO UPDATE SET
                                obs_count   = excluded.obs_count,
                                co_occurred = excluded.co_occurred,
                                last_seen   = excluded.last_seen;",
                            ("@cause",      causal.Cause),
                            ("@effect",     causal.Effect),
                            ("@confounder", causal.Confounder),
                            ("@obs_count",  causal.Count),
                            ("@co_occurred",causal.CoOccurred),
                            ("@last_seen",  causal.LastSeen.ToString("o")));
                        break;

                    // ── temporal_sequences ───────────────────────────────────
                    case RecordTemporalSequenceOp temporal:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT OR IGNORE INTO temporal_sequences
                                (sequence_id, file_sequence, recorded_at)
                            VALUES (@sequence_id, @file_sequence, @recorded_at);",
                            ("@sequence_id",   temporal.SequenceId),
                            ("@file_sequence", temporal.FileSequenceJson),
                            ("@recorded_at",   temporal.RecordedAt.ToString("o")));
                        break;

                    // ── bayesian_beliefs ─────────────────────────────────────
                    case UpsertBayesianBeliefOp bayesian:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO bayesian_beliefs
                                (proposition, posterior, observation_count, last_updated)
                            VALUES (@proposition, @posterior, @observation_count, @last_updated)
                            ON CONFLICT(proposition) DO UPDATE SET
                                posterior         = excluded.posterior,
                                observation_count = excluded.observation_count,
                                last_updated      = excluded.last_updated;",
                            ("@proposition",       bayesian.Proposition),
                            ("@posterior",         bayesian.Posterior),
                            ("@observation_count", bayesian.ObservationCount),
                            ("@last_updated",      bayesian.LastUpdated.ToString("o")));
                        break;

                    // ── struggle_signals ─────────────────────────────────────
                    case RecordStruggleSignalOp struggle:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT OR IGNORE INTO struggle_signals
                                (signal_id, scope, file_path, signal_type, intensity, recorded_at)
                            VALUES (@signal_id, @scope, @file_path, @signal_type, @intensity, @recorded_at);",
                            ("@signal_id",   struggle.SignalId),
                            ("@scope",       struggle.Scope),
                            ("@file_path",   struggle.FilePath),
                            ("@signal_type", struggle.SignalType),
                            ("@intensity",   struggle.Intensity),
                            ("@recorded_at", struggle.RecordedAt.ToString("o")));
                        break;

                    // ── file_analysis_cache ───────────────────────────────────
                    case UpsertFileAnalysisCacheOp cache:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO file_analysis_cache
                                (project_path, file_path, content_hash, risk_score,
                                 security_findings, style_patterns, semantic_enrichment,
                                 full_report_json, analysis_version, committee_verdict, committee_score,
                                 intent, analyzed_at)
                            VALUES
                                (@project_path, @file_path, @content_hash, @risk_score,
                                 @security_findings, @style_patterns, @semantic_enrichment,
                                 @full_report_json, @analysis_version, @committee_verdict, @committee_score,
                                 @intent, @analyzed_at)
                            ON CONFLICT(project_path, file_path) DO UPDATE SET
                                content_hash         = excluded.content_hash,
                                risk_score           = excluded.risk_score,
                                security_findings    = excluded.security_findings,
                                style_patterns       = excluded.style_patterns,
                                semantic_enrichment  = excluded.semantic_enrichment,
                                full_report_json     = excluded.full_report_json,
                                analysis_version     = excluded.analysis_version,
                                committee_verdict    = excluded.committee_verdict,
                                committee_score      = excluded.committee_score,
                                intent               = excluded.intent,
                                analyzed_at          = excluded.analyzed_at;",
                            ("@project_path",         cache.ProjectPath),
                            ("@file_path",            cache.FilePath),
                            ("@content_hash",         cache.ContentHash),
                            ("@risk_score",           cache.RiskScore),
                            ("@security_findings",    cache.SecurityFindingsJson),
                            ("@style_patterns",       cache.StylePatternsJson),
                            ("@semantic_enrichment",  (object?)cache.SemanticEnrichmentJson ?? DBNull.Value),
                            ("@full_report_json",     (object?)cache.FullReportJson ?? DBNull.Value),
                            ("@analysis_version",     cache.AnalysisVersion),
                            ("@committee_verdict",    cache.CommitteeVerdict),
                            ("@committee_score",      cache.CommitteeScore),
                            ("@intent",               cache.Intent),
                            ("@analyzed_at",          cache.AnalyzedAt.ToString("o")));
                        break;

                    // ── goals ──────────────────────────────────────────────────
                    case RecordGoalOp goal:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO goals (goal_id, title, status, created_at)
                            VALUES (@goal_id, @title, @status, @created_at)
                            ON CONFLICT(goal_id) DO UPDATE SET
                                status     = excluded.status,
                                created_at = excluded.created_at;",
                            ("@goal_id",    goal.GoalId),
                            ("@title",      goal.Title),
                            ("@status",     goal.Status),
                            ("@created_at", goal.CreatedAt.ToString("o")));
                        break;

                    // ── decisions ──────────────────────────────────────────────
                    case RecordDecisionOp dec:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO decisions (decision_id, goal_id, hypothesis_id, utility, rationale, recorded_at)
                            VALUES (@decision_id, @goal_id, @hypothesis_id, @utility, @rationale, @recorded_at)
                            ON CONFLICT(decision_id) DO UPDATE SET
                                goal_id       = excluded.goal_id,
                                hypothesis_id = excluded.hypothesis_id,
                                utility       = excluded.utility,
                                rationale     = excluded.rationale,
                                recorded_at   = excluded.recorded_at;",
                            ("@decision_id",   dec.DecisionId),
                            ("@goal_id",       dec.GoalId),
                            ("@hypothesis_id", dec.HypothesisId),
                            ("@utility",       dec.Utility),
                            ("@rationale",     dec.Rationale),
                            ("@recorded_at",   dec.RecordedAt.ToString("o")));
                        break;

                    // ── provenance_edges ───────────────────────────────────────
                    case RecordProvenanceEdgeOp edge:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO provenance_edges (edge_id, source_id, target_id, relation, recorded_at)
                            VALUES (@edge_id, @source_id, @target_id, @relation, @recorded_at)
                            ON CONFLICT(edge_id) DO UPDATE SET
                                source_id   = excluded.source_id,
                                target_id   = excluded.target_id,
                                relation    = excluded.relation,
                                recorded_at = excluded.recorded_at;",
                            ("@edge_id",     edge.EdgeId),
                            ("@source_id",   edge.SourceId),
                            ("@target_id",   edge.TargetId),
                            ("@relation",    edge.Relation),
                            ("@recorded_at", edge.RecordedAt.ToString("o")));
                        break;

                    // ── action_outcomes ────────────────────────────────────────
                    case RecordActionOutcomeOp outcome:
                        await ExecAsync(connection, transaction, cancellationToken, @"
                            INSERT INTO action_outcomes (action_id, is_success, output, duration_ms, recorded_at)
                            VALUES (@action_id, @is_success, @output, @duration_ms, @recorded_at)
                            ON CONFLICT(action_id) DO UPDATE SET
                                is_success  = excluded.is_success,
                                output      = excluded.output,
                                duration_ms = excluded.duration_ms,
                                recorded_at = excluded.recorded_at;",
                            ("@action_id",   outcome.ActionId),
                            ("@is_success",  outcome.IsSuccess ? 1 : 0),
                            ("@output",      outcome.LogOutput),
                            ("@duration_ms", outcome.DurationMs),
                            ("@recorded_at", outcome.RecordedAt.ToString("o")));
                        break;
                }
            }

            await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
                success = true;
            }
            catch (Exception ex)
            {
                retryCount++;
                _logger?.LogWarning(ex, "Database flush failed. Attempt {Attempt} of 3. Retrying with backoff...", retryCount);

                if (retryCount < 3)
                {
                    await Task.Delay(1000 * retryCount, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        if (!success)
        {
            _logger?.LogError("Permanent database write failure. Dumping {Count} operations to fallback log.", batch.Count);
            try
            {
                string fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "failed_db_writes.log");
                var lines = batch.Select(op => $"[{DateTime.UtcNow:o}][FAIL] {op}");
                await File.AppendAllLinesAsync(fallbackPath, lines, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception logEx)
            {
                _logger?.LogCritical(logEx, "Failed to write fallback log! Database operations are permanently lost.");
            }
        }

        batch.Clear();
    }

    /// <summary>Helper: create and execute a parameterised SQLite command inside a transaction.</summary>
    private static async Task ExecAsync(
        SqliteConnection connection,
        SqliteTransaction transaction,
        CancellationToken ct,
        string sql,
        params (string Name, object? Value)[] parameters)
    {
        using var cmd = connection.CreateCommand();
        cmd.Transaction = transaction;
        cmd.CommandText = sql;
        foreach (var (name, value) in parameters)
            cmd.Parameters.AddWithValue(name, value ?? DBNull.Value);
        await cmd.ExecuteNonQueryAsync(ct).ConfigureAwait(false);
    }
}
