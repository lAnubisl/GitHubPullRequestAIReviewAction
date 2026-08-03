using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Helpers;

public sealed class GitHubContextReader : IContextReader<PullRequestContext>
{
    private readonly IConfigurationHelper _configuration;
    private readonly Lazy<Task<PullRequestContext>> _context;
    private readonly ILogger _logger;

    public GitHubContextReader(IConfigurationHelper configuration, ILogger logger)
    {
        _configuration = configuration;
        _logger = logger;
        _context = new Lazy<Task<PullRequestContext>>(ReadCoreAsync);
    }

    public Task<PullRequestContext> ReadAsync()
        => _context.Value;

    private async Task<PullRequestContext> ReadCoreAsync()
    {
        await using var stream = File.OpenRead(_configuration.EventPath);
        using var document = await JsonDocument.ParseAsync(stream);
        var root = document.RootElement;

        // Read the internals of the GitHub pull_request event.
        // See https://docs.github.com/en/webhooks/webhook-events-and-payloads#pull_request
        if (!root.TryGetProperty("pull_request", out var pullRequest))
        {
            throw new ControlledFailureException(ExitCodes.ConfigurationFailure, "This action requires a pull request event context. Configure the consumer workflow with a pull_request trigger.");
        }

        var number = GetInt(root, "number");
        if (number <= 0)
        {
            number = GetInt(pullRequest, "number");
        }

        if (number <= 0)
        {
            throw new ControlledFailureException(ExitCodes.ConfigurationFailure, "Could not infer the pull request number from GITHUB_EVENT_PATH.");
        }

        var baseElement = pullRequest.GetProperty("base");
        var headElement = pullRequest.GetProperty("head");
        var triggeringLabel = root.TryGetProperty("label", out var label)
            && label.ValueKind == JsonValueKind.Object
            ? GetString(label, "name")
            : string.Empty;
        PullRequestContext context = new(
            _configuration.Repository,
            number,
            GetString(baseElement, "ref"),
            GetString(baseElement, "sha"),
            GetString(headElement, "ref"),
            GetString(headElement, "sha"),
            GetString(pullRequest, "title"),
            GetString(pullRequest, "body"),
            GetString(root, "action"),
            triggeringLabel);

        _logger.Info($"Reviewing {context.Repository} pull request #{context.PullRequestNumber}.");
        return context;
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
