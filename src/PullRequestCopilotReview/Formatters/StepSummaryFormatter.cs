using System.Text;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Formatters;

public static class StepSummaryFormatter
{
    public static string Format(ReviewResult reviewResult, PullRequestContext pullRequestContext, IReadOnlyList<PullRequestFile> pullRequestFiles)
    {
        var builder = new StringBuilder();
        builder.AppendLine("# AI Pull Request Review");
        builder.AppendLine();
        builder.AppendLine($"Repository: `{pullRequestContext.Repository}`");
        builder.AppendLine($"Pull request: `#{pullRequestContext.PullRequestNumber}`");
        builder.AppendLine($"Files reviewed: `{pullRequestFiles.Count}`");
        builder.AppendLine();
        builder.AppendLine("## Summary");
        builder.AppendLine(reviewResult.Summary);
        builder.AppendLine();
        builder.AppendLine("## Findings");

        if (reviewResult.Findings.Count == 0)
        {
            builder.AppendLine("No findings met the configured threshold.");
        }
        else
        {
            foreach (var finding in reviewResult.Findings)
            {
                builder.AppendLine($"- **{finding.Severity}** `{finding.File}:{finding.Line}` {finding.Title}");
            }
        }

        return builder.ToString();
    }
}
