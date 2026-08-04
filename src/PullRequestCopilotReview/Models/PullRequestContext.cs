using System.Text.Json;

namespace PullRequestCopilotReview.Models;

public sealed record PullRequestContext(
    string Repository,
    int PullRequestNumber,
    string BaseRef,
    string BaseSha,
    string HeadRef,
    string HeadSha,
    string Title = "",
    string Body = "",
    string EventAction = "",
    string TriggeringLabel = "")
{
    public static PullRequestContext Parse(string repository, JsonElement githubEvent)
    {
        // Read the internals of the GitHub pull_request event.
        // See https://docs.github.com/en/webhooks/webhook-events-and-payloads#pull_request
        if (!githubEvent.TryGetProperty("pull_request", out var pullRequest))
        {
            throw new ControlledFailureException(ExitCodes.ConfigurationFailure, "This action requires a pull request event context. Configure the consumer workflow with a pull_request trigger.");
        }

        var pullRequestNumber = GetInt(githubEvent, "number");
        if (pullRequestNumber <= 0)
        {
            pullRequestNumber = GetInt(pullRequest, "number");
        }

        if (pullRequestNumber <= 0)
        {
            throw new ControlledFailureException(ExitCodes.ConfigurationFailure, "Could not infer the pull request number from GITHUB_EVENT_PATH.");
        }

        var baseElement = pullRequest.GetProperty("base");
        var headElement = pullRequest.GetProperty("head");
        var triggeringLabel = githubEvent.TryGetProperty("label", out var label)
            && label.ValueKind == JsonValueKind.Object
            ? GetString(label, "name")
            : string.Empty;

        return new PullRequestContext(
            repository,
            pullRequestNumber,
            GetString(baseElement, "ref"),
            GetString(baseElement, "sha"),
            GetString(headElement, "ref"),
            GetString(headElement, "sha"),
            GetString(pullRequest, "title"),
            GetString(pullRequest, "body"),
            GetString(githubEvent, "action"),
            triggeringLabel);
    }

    private static int GetInt(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property))
        {
            return 0;
        }

        return property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out var value) ? value : 0;
    }

    private static string GetString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var property))
        {
            return string.Empty;
        }

        return property.GetString() ?? string.Empty;
    }
}
