using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class PullRequestReviewApp : IReviewApplication
{
    private readonly ILogger _logger;
    private readonly IConfigurationHelper _configuration;
    private readonly IContextReader<PullRequestContext> _pullRequestContextReader;
    private readonly IGitHubClient _githubClient;
    private readonly IJiraIssueKeyDetector _jiraIssueKeyDetector;
    private readonly IContextReader<string?, JiraIssueContext?> _jiraContextReader;
    private readonly IPromptBuilder _promptBuilder;
    private readonly ICopilotRunner _copilotRunner;
    private readonly IStepSummaryWriter _summaryWriter;
    private readonly IPathFilter _pathFilter;
    private readonly ISecretMasker _secretMasker;

    public PullRequestReviewApp(
        ILogger logger,
        IConfigurationHelper configuration,
        IContextReader<PullRequestContext> pullRequestContextReader,
        IGitHubClient githubClient,
        IJiraIssueKeyDetector jiraIssueKeyDetector,
        IContextReader<string?, JiraIssueContext?> jiraContextReader,
        IPromptBuilder promptBuilder,
        ICopilotRunner copilotRunner,
        IStepSummaryWriter summaryWriter,
        IPathFilter pathFilter,
        ISecretMasker secretMasker)
    {
        _logger = logger;
        _configuration = configuration;
        _pullRequestContextReader = pullRequestContextReader;
        _githubClient = githubClient;
        _jiraIssueKeyDetector = jiraIssueKeyDetector;
        _jiraContextReader = jiraContextReader;
        _promptBuilder = promptBuilder;
        _copilotRunner = copilotRunner;
        _summaryWriter = summaryWriter;
        _pathFilter = pathFilter;
        _secretMasker = secretMasker;
    }

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _secretMasker.Mask();
            PullRequestContext pullRequestContext = await _pullRequestContextReader.ReadAsync();
            await _githubClient.TryRemoveTriggeringLabelAsync(pullRequestContext, cancellationToken);
            _logger.Info($"Copilot repository workspace: {_configuration.Workspace} expected pull request HEAD: {pullRequestContext.HeadSha}).");
            JiraIssueContext? jiraIssueContext = await GetJiraIssueContextAsync(pullRequestContext);
            IReadOnlyList<PullRequestFile> files = await _githubClient.GetChangedFilesAsync(pullRequestContext, cancellationToken);
            IReadOnlyList<PullRequestFile> filteredFiles = _pathFilter.Apply(files, _configuration.ExcludePaths);
            string prompt = _promptBuilder.Build(pullRequestContext, filteredFiles, jiraIssueContext);
            ReviewResult review = await _copilotRunner.RunReviewAsync(prompt, filteredFiles, cancellationToken);
            await _summaryWriter.WriteAsync(pullRequestContext, filteredFiles, review, cancellationToken);
            var published = await _githubClient.PublishReviewAsync(pullRequestContext, filteredFiles, review, cancellationToken);
            if (published.FallbackFindings.Count > 0) _logger.Warning($"{published.FallbackFindings.Count} finding(s) could not be mapped safely to the PR diff and were included in the summary comment.");
            if (_configuration.FailOnFindings && review.Findings.Count > 0) throw new ControlledFailureException(ExitCodes.FindingsFailure, "Review findings met fail_on_findings criteria.");
            return ExitCodes.Success;
        }
        catch (ControlledFailureException ex) { _logger.Error(ex.Message); return ex.ExitCode; }
        catch (Exception ex) { _logger.Error(ex.ToString()); return ExitCodes.UnexpectedFailure; }
    }

    private async Task<JiraIssueContext?> GetJiraIssueContextAsync(PullRequestContext pullRequestContext)
    {
        if (_configuration.JiraEnabled is not true) return null;
        string? jiraIssueKey = _jiraIssueKeyDetector.Detect(pullRequestContext, _configuration.JiraProjectKey!);
        return await _jiraContextReader.ReadAsync(jiraIssueKey);
    }
}
