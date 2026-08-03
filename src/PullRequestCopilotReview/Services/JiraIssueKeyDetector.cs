using System.Text.RegularExpressions;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class JiraIssueKeyDetector : IJiraIssueKeyDetector
{
    public string? Detect(PullRequestContext context, string projectKey)
    {
        var pattern = $@"(?<![A-Z0-9]){Regex.Escape(projectKey)}-[1-9][0-9]*(?![0-9])";
        var regex = new Regex(
            pattern,
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
            TimeSpan.FromSeconds(1));

        foreach (var candidate in new[] { context.HeadRef, context.Title, context.Body })
        {
            var match = regex.Match(candidate ?? string.Empty);
            if (match.Success)
            {
                return match.Value.ToUpperInvariant();
            }
        }

        return null;
    }
}
