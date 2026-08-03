using System.Text.Json;

namespace PullRequestCopilotReview.Models;

public sealed class PullRequestContext
{
    public PullRequestContext(string repository, JsonElement githubEvent)
    {
        Repository = repository;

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

        PullRequestNumber = pullRequestNumber;
        BaseRef = GetString(baseElement, "ref");
        BaseSha = GetString(baseElement, "sha");
        HeadRef = GetString(headElement, "ref");
        HeadSha = GetString(headElement, "sha");
        Title = GetString(pullRequest, "title");
        Body = GetString(pullRequest, "body");
        EventAction = GetString(githubEvent, "action");
        TriggeringLabel = githubEvent.TryGetProperty("label", out var label)
            && label.ValueKind == JsonValueKind.Object
            ? GetString(label, "name")
            : string.Empty;
    }

    public PullRequestContext(
        string repository,
        int pullRequestNumber,
        string baseRef,
        string baseSha,
        string headRef,
        string headSha,
        string title = "",
        string body = "",
        string eventAction = "",
        string triggeringLabel = "")
    {
        Repository = repository;
        PullRequestNumber = pullRequestNumber;
        BaseRef = baseRef;
        BaseSha = baseSha;
        HeadRef = headRef;
        HeadSha = headSha;
        Title = title;
        Body = body;
        EventAction = eventAction;
        TriggeringLabel = triggeringLabel;
    }

    public string Repository { get; }

    public int PullRequestNumber { get; }

    public string BaseRef { get; }

    public string BaseSha { get; }

    public string HeadRef { get; }

    public string HeadSha { get; }

    public string Title { get; }

    public string Body { get; }

    public string EventAction { get; }

    public string TriggeringLabel { get; }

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
