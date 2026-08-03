using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Interfaces;

public interface IJiraContextService
{
    Task<JiraIssueContext?> GetAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default);
}
