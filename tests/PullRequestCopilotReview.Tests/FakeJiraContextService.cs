using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Tests;

internal sealed class FakeJiraContextService(JiraIssueContext? issue = null) : IContextReader<string?, JiraIssueContext?>
{
    public int Calls { get; private set; }
    public string? IssueKey { get; private set; }

    public Task<JiraIssueContext?> ReadAsync(string? issueKey = default)
    {
        Calls++;
        IssueKey = issueKey;
        return Task.FromResult(issue);
    }
}
