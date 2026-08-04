using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Formatters;

public static class PullRequestCommentFormatter
{
    public static string Format(ReviewResult review, IReadOnlyList<ReviewFinding> fallbackFindings)
    {
        var findings = fallbackFindings.Count > 0 ? fallbackFindings : review.Findings;
        var lines = new List<string>
        {
            "## AI Pull Request Review",
            string.Empty,
            review.Summary,
            string.Empty,
            "### Findings"
        };

        if (findings.Count == 0)
        {
            lines.Add("No findings met the configured threshold.");
        }
        else
        {
            lines.AddRange(findings.Select(Format));
        }

        return string.Join(Environment.NewLine, lines);
    }

    public static string Format(ReviewFinding finding)
        => $"**{finding.Severity}** `{finding.File}:{finding.Line}` - {finding.Title}{Environment.NewLine}{finding.Body}";
}
