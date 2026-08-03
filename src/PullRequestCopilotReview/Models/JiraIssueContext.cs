namespace PullRequestCopilotReview.Models;

public sealed record JiraIssueContext(
    string Key,
    string Url,
    string Summary,
    string Description,
    string IssueType,
    string Status,
    string Priority,
    IReadOnlyList<string> Labels,
    IReadOnlyList<string> Components,
    IReadOnlyList<string> FixVersions);
