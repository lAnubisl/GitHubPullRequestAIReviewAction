namespace PullRequestCopilotReview.Interfaces;

public interface IConfigurationHelper
{
    int MaxFindings { get; }
    string MinSeverity { get; }
    IReadOnlyList<string> ExcludePaths { get; }
    string? CopilotModel { get; }
    string? CopilotExtraInstructions { get; }
    bool FailOnFindings { get; }
    string? JiraUrl => null;
    string? JiraProjectKey => null;
    string? JiraAccessToken => null;
    bool JiraEnabled => false;
    string GitHubToken { get; }
    string CopilotToken { get; }
    string Repository { get; }
    /// <summary>
    /// The POST payload of the webhook event that triggered the workflow. GitHub rewrites this each time an action executes to isolate file content between actions.
    /// https://docs.github.com/en/actions/reference/runners/github-hosted-runners#file-systems
    /// </summary>
    string EventPath { get; }
    string Workspace { get; }
    string? StepSummaryPath { get; }
}
