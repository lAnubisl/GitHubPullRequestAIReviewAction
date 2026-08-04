using PullRequestCopilotReview.Helpers;
using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Tests;

public sealed class GitHubSecretMaskerTests
{
    [Fact]
    public void Mask_UsesSupportedSecretsFromConfiguration()
    {
        using var output = new StringWriter();
        var originalOutput = Console.Out;

        try
        {
            Console.SetOut(output);
            new GitHubSecretMasker(new Configuration()).Mask();
        }
        finally
        {
            Console.SetOut(originalOutput);
        }

        Assert.Equal(
            ["::add-mask::github-secret", "::add-mask::copilot-secret", "::add-mask::jira-secret"],
            output.ToString().Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries));
    }

    private sealed class Configuration : IConfigurationHelper
    {
        public int MaxFindings => 10;
        public string MinSeverity => "low";
        public IReadOnlyList<string> ExcludePaths => [];
        public string? CopilotModel => null;
        public string? CopilotExtraInstructions => null;
        public bool FailOnFindings => false;
        public string? JiraAccessToken => "jira-secret";
        public string GitHubToken => "github-secret";
        public string CopilotToken => "copilot-secret";
        public string Repository => "owner/repository";
        public string EventPath => "event.json";
        public string Workspace => ".";
        public string? StepSummaryPath => null;
    }
}
