using CodexEngine.Core;
using Microsoft.Data.Sqlite;

namespace CodexEngine.Persistence;

/// <summary>
/// Singleton service managing SQLite database initialization, schema creation, and connections.
/// Design rationale: WAL mode and WITHOUT ROWID tables eliminate rowid overhead and enable fast concurrency with zero memory bloat.
/// All intelligence layers, user behaviour, and project analysis results are fully persisted across restarts.
/// </summary>
public class Database
{
    public string DbPath { get; }
    public string ConnectionString { get; }

    public Database(string dbPath)
    {
        if (string.IsNullOrWhiteSpace(dbPath))
            throw new ArgumentNullException(nameof(dbPath));

        DbPath = Path.GetFullPath(dbPath);
        string? directory = Path.GetDirectoryName(DbPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        ConnectionString = $"Data Source={DbPath};Default Timeout=5;Cache=Shared;";
        InitializeDatabase();
    }

    public Database(CodexConfig config)
        : this(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data", "codex.db"))
    {
    }

    /// <summary>Creates and returns a new SqliteConnection.</summary>
    public SqliteConnection CreateConnection() => new SqliteConnection(ConnectionString);

    /// <summary>
    /// Initializes SQLite PRAGMAs (WAL mode, normal synchronous) and creates ALL tables if missing.
    /// Schema covers: tendencies, markov_transitions, git_sessions, episodic_episodes,
    /// causal_observations, temporal_sequences, bayesian_beliefs, struggle_signals, file_analysis_cache.
    /// </summary>
    private void InitializeDatabase()
    {
        using var connection = CreateConnection();
        connection.Open();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            PRAGMA journal_mode = WAL;
            PRAGMA synchronous = NORMAL;
            PRAGMA busy_timeout = 5000;
            PRAGMA wal_autocheckpoint = 1000;

            -- ── ORIGINAL TABLES ──────────────────────────────────────────────

            CREATE TABLE IF NOT EXISTS tendencies (
                scope       TEXT NOT NULL,
                dimension   TEXT NOT NULL,
                alpha       REAL NOT NULL,
                beta        REAL NOT NULL,
                last_seen   TEXT NOT NULL,
                PRIMARY KEY (scope, dimension)
            ) WITHOUT ROWID;

            CREATE TABLE IF NOT EXISTS markov_transitions (
                from_file        TEXT    NOT NULL,
                to_file          TEXT    NOT NULL,
                transition_count INTEGER NOT NULL DEFAULT 1,
                last_seen        TEXT    NOT NULL,
                PRIMARY KEY (from_file, to_file)
            ) WITHOUT ROWID;

            CREATE TABLE IF NOT EXISTS git_sessions (
                developer    TEXT NOT NULL,
                started_at   TEXT NOT NULL,
                committed_at TEXT NOT NULL,
                PRIMARY KEY (developer, started_at)
            ) WITHOUT ROWID;

            -- ── EPISODIC MEMORY ───────────────────────────────────────────────
            -- Long-term episodes captured from Git commits and coding sessions.
            -- Survives restarts and accumulates entire developer history.

            CREATE TABLE IF NOT EXISTS episodic_episodes (
                episode_id    TEXT    NOT NULL,
                scope         TEXT    NOT NULL,
                rationale     TEXT    NOT NULL,
                changed_files TEXT    NOT NULL,  -- JSON array
                build_success INTEGER NOT NULL,
                recorded_at   TEXT    NOT NULL,
                PRIMARY KEY (episode_id)
            );

            -- ── CAUSAL OBSERVATIONS ───────────────────────────────────────────
            -- Pearl Do-Calculus observation triplets (cause, effect, confounder).
            -- Accumulates to compute true causal effects vs spurious correlations.

            CREATE TABLE IF NOT EXISTS causal_observations (
                cause       TEXT    NOT NULL,
                effect      TEXT    NOT NULL,
                confounder  TEXT    NOT NULL,
                obs_count   INTEGER NOT NULL DEFAULT 1,
                co_occurred INTEGER NOT NULL DEFAULT 0,
                last_seen   TEXT    NOT NULL,
                PRIMARY KEY (cause, effect, confounder)
            ) WITHOUT ROWID;

            -- ── TEMPORAL SEQUENCES ────────────────────────────────────────────
            -- GSP workflow sequences recorded per Git session.
            -- Used to mine multi-session edit workflow patterns.

            CREATE TABLE IF NOT EXISTS temporal_sequences (
                sequence_id   TEXT NOT NULL,
                file_sequence TEXT NOT NULL,  -- JSON array
                recorded_at   TEXT NOT NULL,
                PRIMARY KEY (sequence_id)
            );

            -- ── BAYESIAN BELIEFS ──────────────────────────────────────────────
            -- Online Bayesian posterior beliefs per developer style proposition.
            -- Accumulates across all sessions to build a long-term style model.

            CREATE TABLE IF NOT EXISTS bayesian_beliefs (
                proposition       TEXT    NOT NULL,
                posterior         REAL    NOT NULL,
                observation_count INTEGER NOT NULL DEFAULT 0,
                last_updated      TEXT    NOT NULL,
                PRIMARY KEY (proposition)
            ) WITHOUT ROWID;

            -- ── STRUGGLE SIGNALS ──────────────────────────────────────────────
            -- Detected developer struggle signals (RapidFileSwitching, RepeatedReopen, etc.)
            -- Retained for long-term pattern analysis across sessions.

            CREATE TABLE IF NOT EXISTS struggle_signals (
                signal_id   TEXT NOT NULL,
                scope       TEXT NOT NULL,
                file_path   TEXT NOT NULL,
                signal_type TEXT NOT NULL,
                intensity   REAL NOT NULL,
                recorded_at TEXT NOT NULL,
                PRIMARY KEY (signal_id)
            );

            CREATE TABLE IF NOT EXISTS file_analysis_cache (
                project_path         TEXT NOT NULL,
                file_path            TEXT NOT NULL,
                content_hash         TEXT NOT NULL,
                risk_score           REAL NOT NULL,
                security_findings    TEXT NOT NULL,  -- JSON array
                style_patterns       TEXT NOT NULL,  -- JSON array
                semantic_enrichment  TEXT,           -- JSON (nullable)
                full_report_json     TEXT,           -- Full UnifiedIntelligenceReport JSON (nullable)
                analysis_version     INTEGER NOT NULL DEFAULT 1,
                committee_verdict    TEXT NOT NULL,
                committee_score      REAL NOT NULL,
                intent               TEXT NOT NULL,
                analyzed_at          TEXT NOT NULL,
                PRIMARY KEY (project_path, file_path)
            ) WITHOUT ROWID;

            -- ── COGNITIVE STATE SCHEMAS ───────────────────────────────────────
            CREATE TABLE IF NOT EXISTS goals (
                goal_id    TEXT NOT NULL,
                title      TEXT NOT NULL,
                status     TEXT NOT NULL,
                created_at TEXT NOT NULL,
                PRIMARY KEY (goal_id)
            ) WITHOUT ROWID;

            CREATE TABLE IF NOT EXISTS decisions (
                decision_id   TEXT NOT NULL,
                goal_id       TEXT NOT NULL,
                hypothesis_id TEXT NOT NULL,
                utility       REAL NOT NULL,
                rationale     TEXT NOT NULL,
                recorded_at   TEXT NOT NULL,
                PRIMARY KEY (decision_id)
            ) WITHOUT ROWID;

            CREATE TABLE IF NOT EXISTS provenance_edges (
                edge_id      TEXT NOT NULL,
                source_id    TEXT NOT NULL,
                target_id    TEXT NOT NULL,
                relation     TEXT NOT NULL,
                recorded_at  TEXT NOT NULL,
                PRIMARY KEY (edge_id)
            ) WITHOUT ROWID;

            CREATE TABLE IF NOT EXISTS action_outcomes (
                action_id    TEXT NOT NULL,
                is_success   INTEGER NOT NULL,
                output       TEXT NOT NULL,
                duration_ms  REAL NOT NULL,
                recorded_at  TEXT NOT NULL,
                PRIMARY KEY (action_id)
            ) WITHOUT ROWID;

            -- ── PROJECT SYMBOL INDEX ───────────────────────────────────────────
            -- Persisted SymbolDefinition entries for cross-session symbol resolution.

            CREATE TABLE IF NOT EXISTS symbol_index (
                name       TEXT NOT NULL,
                kind       TEXT NOT NULL,
                file_path  TEXT NOT NULL,
                line       INTEGER NOT NULL,
                col        INTEGER NOT NULL,
                scope      TEXT NOT NULL,
                language   TEXT NOT NULL,
                type_annotation TEXT,
                PRIMARY KEY (name, file_path, line)
            ) WITHOUT ROWID;
        ";

        command.ExecuteNonQuery();

        // Idempotent schema migration for pre-existing databases
        try
        {
            using var pragmaCmd = connection.CreateCommand();
            pragmaCmd.CommandText = "PRAGMA table_info(file_analysis_cache);";
            using var reader = pragmaCmd.ExecuteReader();
            bool hasFullReportCol = false;
            while (reader.Read())
            {
                if (string.Equals(reader.GetString(1), "full_report_json", StringComparison.OrdinalIgnoreCase))
                {
                    hasFullReportCol = true;
                    break;
                }
            }
            if (!hasFullReportCol)
            {
                using var alterCmd = connection.CreateCommand();
                alterCmd.CommandText = "ALTER TABLE file_analysis_cache ADD COLUMN full_report_json TEXT;";
                alterCmd.ExecuteNonQuery();
            }
        }
        catch { }
    }

    /// <summary>Performs SQLite VACUUM maintenance to optimize database storage.</summary>
    public void VacuumDatabase()
    {
        try
        {
            using var connection = CreateConnection();
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = "VACUUM; PRAGMA optimize;";
            command.ExecuteNonQuery();
        }
        catch { }
    }
}
