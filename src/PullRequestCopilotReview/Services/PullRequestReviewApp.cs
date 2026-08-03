using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class PullRequestReviewApp : IReviewApplication
{
    private readonly ILogger _logger;
    private readonly IConfigurationHelper _configuration;
    private readonly IGitHubContextReader _contextReader;
    private readonly IGitHubPullRequestService _pullRequestService;
    private readonly IJiraContextService _jiraContextService;
    private readonly IPromptBuilder _promptBuilder;
    private readonly ICopilotRunner _copilotRunner;
    private readonly IStepSummaryWriter _summaryWriter;
    private readonly IReviewPublisher _reviewPublisher;
    private readonly IPathFilter _pathFilter;
    private readonly ISecretMasker _secretMasker;

    public PullRequestReviewApp(ILogger logger, IConfigurationHelper configuration, IGitHubContextReader contextReader, IGitHubPullRequestService pullRequestService, IJiraContextService jiraContextService, IPromptBuilder promptBuilder, ICopilotRunner copilotRunner, IStepSummaryWriter summaryWriter, IReviewPublisher reviewPublisher, IPathFilter pathFilter, ISecretMasker secretMasker)
        => (_logger, _configuration, _contextReader, _pullRequestService, _jiraContextService, _promptBuilder, _copilotRunner, _summaryWriter, _reviewPublisher, _pathFilter, _secretMasker) = (logger, configuration, contextReader, pullRequestService, jiraContextService, promptBuilder, copilotRunner, summaryWriter, reviewPublisher, pathFilter, secretMasker);

    public async Task<int> RunAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            _secretMasker.Mask(_configuration.GitHubToken, _configuration.CopilotToken, _configuration.JiraAccessToken);
            PullRequestContext pullRequestContext = _contextReader.Read();
            _logger.Info($"Reviewing {pullRequestContext.Repository} pull request #{pullRequestContext.PullRequestNumber}.");
            await _pullRequestService.TryRemoveTriggeringLabelAsync(pullRequestContext, cancellationToken);
            _logger.Info($"Copilot repository workspace: {_configuration.Workspace} expected pull request HEAD: {pullRequestContext.HeadSha}).");
            JiraIssueContext? jiraIssueContext = await _jiraContextService.GetAsync(pullRequestContext, cancellationToken);
            IReadOnlyList<PullRequestFile> files = await _pullRequestService.GetChangedFilesAsync(pullRequestContext, cancellationToken);
            IReadOnlyList<PullRequestFile> filteredFiles = _pathFilter.Apply(files, _configuration.ExcludePaths);
            string prompt = _promptBuilder.Build(pullRequestContext, filteredFiles, jiraIssueContext);
            ReviewResult review = await _copilotRunner.RunReviewAsync(prompt, filteredFiles, cancellationToken);
            await _summaryWriter.WriteAsync(pullRequestContext, filteredFiles, review, cancellationToken);
            var published = await _reviewPublisher.PublishAsync(pullRequestContext, filteredFiles, review, cancellationToken);
            if (published.FallbackFindings.Count > 0) _logger.Warning($"{published.FallbackFindings.Count} finding(s) could not be mapped safely to the PR diff and were included in the summary comment.");
            if (_configuration.FailOnFindings && review.Findings.Count > 0) throw new ControlledFailureException(ExitCodes.FindingsFailure, "Review findings met fail_on_findings criteria.");
            return ExitCodes.Success;
        }
        catch (ControlledFailureException ex) { _logger.Error(ex.Message); return ex.ExitCode; }
        catch (Exception ex) { _logger.Error(ex.ToString()); return ExitCodes.UnexpectedFailure; }
    }
}
