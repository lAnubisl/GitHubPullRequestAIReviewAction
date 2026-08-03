using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeJiraContextService(JiraIssueContext? issue = null) : IContextReader<JiraIssueContext?>
{
    public int Calls { get; private set; }

    public Task<JiraIssueContext?> ReadAsync()
    {
        Calls++;
        return Task.FromResult(issue);
    }
}
