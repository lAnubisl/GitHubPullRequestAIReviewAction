using PullRequestCopilotReview.Interfaces;

namespace PullRequestCopilotReview.Helpers;

public sealed class GitHubSecretMasker : ISecretMasker
{
    private readonly IConfigurationHelper _configuration;

    public GitHubSecretMasker(IConfigurationHelper configuration)
    {
        _configuration = configuration;
    }

    public void Mask()
    {
        string?[] secrets =
        [
            _configuration.GitHubToken,
            _configuration.CopilotToken,
            _configuration.JiraAccessToken
        ];

        foreach (var secret in secrets.Where(secret => !string.IsNullOrWhiteSpace(secret)))
        {
            Console.WriteLine($"::add-mask::{secret}");
        }
    }
}
