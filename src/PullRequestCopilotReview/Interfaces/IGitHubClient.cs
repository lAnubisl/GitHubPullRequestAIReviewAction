using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Interfaces;

public interface IGitHubClient
{
    Task TryRemoveTriggeringLabelAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<PullRequestFile>> GetChangedFilesAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default);

    Task<ActionSummary> PublishReviewAsync(
        PullRequestContext context,
        IReadOnlyList<PullRequestFile> files,
        ReviewResult review,
        CancellationToken cancellationToken = default);
}
