using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeJiraContextService(JiraIssueContext? issue = null) : IJiraContextService
{
    public int Calls { get; private set; }

    public Task<JiraIssueContext?> GetAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        Calls++;
        return Task.FromResult(issue);
    }
}
