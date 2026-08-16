using CodexEngine.Core;
using CodexEngine.Learning;
using CodexEngine.Persistence;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace CodexEngine.Watcher;

/// <summary>
/// BackgroundService monitoring Git repository commits and session times.
/// </summary>
public class GitWatcher : BackgroundService
{
    private readonly CodexConfig _config;
    private readonly WriteBatcher _writeBatcher;
    private readonly EpisodicWorkingMemory? _episodicMemory;
    private readonly CausalInferenceEngine? _causalEngine;
    private readonly TemporalPatternMiner? _temporalMiner;
    private readonly ILogger<GitWatcher>? _logger;
    private readonly AdaptiveErrorBudget? _errorBudget;
    private DateTime _sessionStart = DateTime.UtcNow;
    private string? _lastHeadCommitSha;

    public GitWatcher(
        CodexConfig config,
        WriteBatcher writeBatcher,
        EpisodicWorkingMemory? episodicMemory = null,
        CausalInferenceEngine? causalEngine = null,
        TemporalPatternMiner? temporalMiner = null,
        ILogger<GitWatcher>? logger = null,
        AdaptiveErrorBudget? errorBudget = null)
    {
        _config = config ?? throw new ArgumentNullException(nameof(config));
        _writeBatcher = writeBatcher ?? throw new ArgumentNullException(nameof(writeBatcher));
        _episodicMemory = episodicMemory;
        _causalEngine = causalEngine;
        _temporalMiner = temporalMiner;
        _logger = logger;
        _errorBudget = errorBudget;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        string path = _config.ProjectPath ?? Directory.GetCurrentDirectory();

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (LibGit2Sharp.Repository.IsValid(path))
                {
                    string developer = CodexConfig.ResolveDeveloperScope(path, _config);
                    using var repo = new LibGit2Sharp.Repository(path);
                    var headCommit = repo.Head.Tip;
                    if (headCommit != null && headCommit.Sha != _lastHeadCommitSha)
                    {
                        _lastHeadCommitSha = headCommit.Sha;
                        var commitTime = headCommit.Committer.When.UtcDateTime;
                        _writeBatcher.Enqueue(new RecordGitSessionOp(developer, _sessionStart, commitTime));

                        // Wire into Episodic Memory, Causal Inference, and Temporal Mining
                        var changedFiles = headCommit.Tree.Select(e => e.Path).Take(10).ToList();
                        _episodicMemory?.RecordEpisodicEntry(developer, headCommit.MessageShort, changedFiles, buildSuccess: true);
                        _causalEngine?.RecordObservation("GitCommit", "BuildSuccess", developer, effectObserved: true);
                        _temporalMiner?.RecordSessionSequence(changedFiles);

                        _sessionStart = DateTime.UtcNow;
                    }
                }

                await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _errorBudget?.RecordFailure("GitWatcher", ex);
                _logger?.LogError(ex, "Error in GitWatcher execution loop.");
            }
        }
    }
}
