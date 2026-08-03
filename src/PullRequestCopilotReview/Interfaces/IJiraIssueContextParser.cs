using System.Text.Json;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Interfaces;

public interface IJiraIssueContextParser
{
    JiraIssueContext Parse(JsonElement root, string requestedKey, string jiraUrl);
}
