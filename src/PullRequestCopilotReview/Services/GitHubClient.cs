using PullRequestCopilotReview.Formatters;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class GitHubClient : IGitHubClient
{
    private readonly ICommandRunner _commandRunner;
    private readonly IConfigurationHelper _configuration;
    private readonly ILogger _logger;

    public GitHubClient(
        ICommandRunner commandRunner,
        IConfigurationHelper configuration,
        ILogger logger)
    {
        _commandRunner = commandRunner;
        _configuration = configuration;
        _logger = logger;
    }

    public async Task TryRemoveTriggeringLabelAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(context.EventAction, "labeled", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(context.TriggeringLabel))
        {
            // Triggered by a different event or no label specified, do nothing
            return;
        }

        var label = context.TriggeringLabel;
        try
        {
            CommandResult result = await RunApiAsync(
                [
                    "--method", "DELETE",
                    $"repos/{context.Repository}/issues/{context.PullRequestNumber}/labels/{Uri.EscapeDataString(label)}"
                ],
                cancellationToken,
                CommandOutputLogging.CaptureOnly);
            if (result.ExitCode == 0)
            {
                _logger.Info($"Removed triggering label '{label}' from pull request #{context.PullRequestNumber}.");
                return;
            }

            var error = result.StandardError.Trim();
            if (error.Contains("HTTP 404", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Info($"Triggering label '{label}' was already absent from pull request #{context.PullRequestNumber}.");
                return;
            }

            _logger.Warning($"Could not remove triggering label '{label}' from pull request #{context.PullRequestNumber}; the review will continue. {error}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning($"Could not remove triggering label '{label}' from pull request #{context.PullRequestNumber}; the review will continue. {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<PullRequestFile>> GetChangedFilesAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        var result = await RunApiAsync(
            [
                $"repos/{context.Repository}/pulls/{context.PullRequestNumber}/files?per_page=100",
                "--paginate",
                "--slurp" // Slurp all pages into a single response
            ],
            cancellationToken,
            CommandOutputLogging.CaptureOnly);

        if (result.ExitCode != 0)
        {
            throw new ControlledFailureException(ExitCodes.GitHubFailure, $"Failed to fetch changed files: {result.StandardError.Trim()}");
        }

        var files = PullRequestFile.ParseFiles(result.StandardOutput);
        _logger.Info($"Received {files.Count} changed pull request file(s):");
        foreach (var file in files)
        {
            _logger.Info($"- {file.FileName}: {file.Additions + file.Deletions} change(s)");
        }

        return files;
    }

    private Task<CommandResult> PublishFindingAsync(PullRequestContext pullRequestContext, ReviewFinding finding, CancellationToken cancellationToken = default)
        => RunApiAsync(
            [
                $"repos/{pullRequestContext.Repository}/pulls/{pullRequestContext.PullRequestNumber}/comments",
                "--method", "POST",
                "-f", $"body={PullRequestCommentFormatter.Format(finding)}",
                "-f", $"commit_id={pullRequestContext.HeadSha}",
                "-f", $"path={finding.File}",
                "-F", $"line={finding.Line}",
                "-f", "side=RIGHT"
            ],
            cancellationToken);

    private async Task<(int InlinePublished, IReadOnlyList<ReviewFinding> Fallback)> PublishFindingsAsync(
        PullRequestContext context,
        IReadOnlyList<PullRequestFile> files,
        IReadOnlyList<ReviewFinding> findings,
        CancellationToken cancellationToken)
    {
        var fallback = new List<ReviewFinding>();
        var inlinePublished = 0;
        foreach (ReviewFinding finding in findings)
        {
            if (await PublishFindingAsync(context, finding, files, cancellationToken))
            {
                inlinePublished++;
            }
            else
            {
                fallback.Add(finding);
            }
        }

        return (inlinePublished, fallback);
    }

    private async Task<bool> PublishFindingAsync(
        PullRequestContext context,
        ReviewFinding reviewFinding,
        IReadOnlyList<PullRequestFile> files,
        CancellationToken cancellationToken)
    {
        if (!files.Any(file => CanMapFindingToFile(reviewFinding, file)))
        {
            return false;
        }

        var result = await PublishFindingAsync(context, reviewFinding, cancellationToken);
        if (result.ExitCode != 0)
        {
            return false;
        }

        return true;
    }

    public async Task<ActionSummary> PublishReviewAsync(
        PullRequestContext context,
        IReadOnlyList<PullRequestFile> files,
        ReviewResult review,
        CancellationToken cancellationToken = default)
    {
        var (inlinePublished, fallback) = await PublishFindingsAsync(
            context,
            files,
            review.Findings,
            cancellationToken);

        var body = PullRequestCommentFormatter.Format(review, fallback);
        var summaryResult = await RunApiAsync(
            [
                $"repos/{context.Repository}/issues/{context.PullRequestNumber}/comments",
                "--method", "POST",
                "-f", $"body={body}"
            ],
            cancellationToken);

        if (summaryResult.ExitCode != 0)
        {
            throw new ControlledFailureException(ExitCodes.GitHubFailure, $"Failed to publish review summary: {summaryResult.StandardError.Trim()}");
        }

        return new ActionSummary(inlinePublished, fallback);
    }

    public IReadOnlyDictionary<string, string> GitHubEnvironment()
        => new Dictionary<string, string>
        {
            ["GH_TOKEN"] = _configuration.GitHubToken,
            ["GITHUB_TOKEN"] = _configuration.GitHubToken,
            ["NO_COLOR"] = "1"
        };

    public static bool CanMapFindingToFile(ReviewFinding finding, PullRequestFile file)
        => string.Equals(finding.File.Replace('\\', '/'), file.FileName.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
           && file.Hunks.Any(hunk => hunk.NewLines.Contains(finding.Line));

    private Task<CommandResult> RunApiAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        CommandOutputLogging standardOutputLogging = CommandOutputLogging.Stream)
        => _commandRunner.RunAsync(
            new CommandSpec(
                "gh",
                ["api", .. arguments],
                GitHubEnvironment(),
                WorkingDirectory: _configuration.Workspace,
                StandardOutputLogging: standardOutputLogging),
            cancellationToken);
}
