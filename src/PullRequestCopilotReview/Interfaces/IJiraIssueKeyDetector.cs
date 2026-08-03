using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Interfaces;

public interface IJiraIssueKeyDetector
{
    string? Detect(PullRequestContext context, string projectKey);
}
