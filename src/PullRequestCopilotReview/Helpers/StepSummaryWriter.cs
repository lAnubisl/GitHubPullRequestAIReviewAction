using PullRequestCopilotReview.Formatters;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Helpers;

public sealed class StepSummaryWriter : IStepSummaryWriter
{
    private readonly IConfigurationHelper _configuration;

    public StepSummaryWriter(IConfigurationHelper configuration)
    {
        _configuration = configuration;
    }

    public async Task WriteAsync(
        PullRequestContext context,
        IReadOnlyList<PullRequestFile> files,
        ReviewResult review,
        CancellationToken cancellationToken = default)
    {
        if (_configuration.StepSummaryPath is null)
        {
            return;
        }

        var formattedSummary = StepSummaryFormatter.Format(review, context, files);
        await File.AppendAllTextAsync(_configuration.StepSummaryPath, formattedSummary, cancellationToken);
    }
}
