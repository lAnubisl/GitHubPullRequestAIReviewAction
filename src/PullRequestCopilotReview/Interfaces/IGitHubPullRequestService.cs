using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Interfaces;

public interface IGitHubPullRequestService
{
    Task TryRemoveTriggeringLabelAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PullRequestFile>> GetChangedFilesAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default);
}
