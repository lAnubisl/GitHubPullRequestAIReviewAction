using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class GitHubPullRequestService : IGitHubPullRequestService
{
    private readonly ICommandRunner _commandRunner;
    private readonly IConfigurationHelper _configuration;
    private readonly IDiffParser _diffParser;
    private readonly ILogger _logger;

    public GitHubPullRequestService(
        ICommandRunner commandRunner,
        IConfigurationHelper configuration,
        IDiffParser diffParser,
        ILogger logger)
    {
        _commandRunner = commandRunner;
        _configuration = configuration;
        _diffParser = diffParser;
        _logger = logger;
    }

    public async Task TryRemoveTriggeringLabelAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        if (!string.Equals(context.EventAction, "labeled", StringComparison.Ordinal)
            || string.IsNullOrWhiteSpace(context.TriggeringLabel))
        {
            return;
        }

        var label = context.TriggeringLabel;
        try
        {
            var result = await _commandRunner.RunAsync(
                new CommandSpec(
                    "gh",
                    new[]
                    {
                        "api",
                        "--method",
                        "DELETE",
                        $"repos/{context.Repository}/issues/{context.PullRequestNumber}/labels/{Uri.EscapeDataString(label)}"
                    },
                    GitHubEnvironment(),
                    WorkingDirectory: _configuration.Workspace,
                    StandardOutputLogging: CommandOutputLogging.CaptureOnly),
                cancellationToken);

            if (result.ExitCode == 0)
            {
                _logger.Info($"Removed triggering label '{label}' from pull request #{context.PullRequestNumber}.");
                return;
            }

            var error = result.StandardError.Trim();
            if (error.Contains("HTTP 404", StringComparison.OrdinalIgnoreCase))
            {
                _logger.Info($"Triggering label '{label}' was already absent from pull request #{context.PullRequestNumber}.");
                return;
            }

            _logger.Warning($"Could not remove triggering label '{label}' from pull request #{context.PullRequestNumber}; the review will continue. {error}");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.Warning($"Could not remove triggering label '{label}' from pull request #{context.PullRequestNumber}; the review will continue. {ex.Message}");
        }
    }

    public async Task<IReadOnlyList<PullRequestFile>> GetChangedFilesAsync(
        PullRequestContext context,
        CancellationToken cancellationToken = default)
    {
        var result = await _commandRunner.RunAsync(
            new CommandSpec(
                "gh",
                new[]
                {
                    "api",
                    $"repos/{context.Repository}/pulls/{context.PullRequestNumber}/files?per_page=100",
                    "--paginate",
                    "--slurp"
                },
                GitHubEnvironment(),
                WorkingDirectory: _configuration.Workspace,
                StandardOutputLogging: CommandOutputLogging.CaptureOnly),
            cancellationToken);

        if (result.ExitCode != 0)
        {
            throw new ControlledFailureException(ExitCodes.GitHubFailure, $"Failed to fetch changed files: {result.StandardError.Trim()}");
        }

        var dto = ParseFiles(result.StandardOutput);
        _logger.Info($"Received {dto.Count} changed pull request file(s):");
        foreach (var file in dto)
        {
            _logger.Info($"- {file.FileName ?? string.Empty}: {file.Additions + file.Deletions} change(s)");
        }

        return dto.Select(file =>
        {
            var patch = Truncate(file.Patch, 120_000);
            var hunks = _diffParser.Parse(patch).ToArray();
            return new PullRequestFile(
                file.FileName ?? string.Empty,
                file.Status ?? "modified",
                file.Additions,
                file.Deletions,
                patch,
                hunks);
        }).ToArray();
    }

    public IReadOnlyDictionary<string, string> GitHubEnvironment()
        => new Dictionary<string, string>
        {
            ["GH_TOKEN"] = _configuration.GitHubToken,
            ["GITHUB_TOKEN"] = _configuration.GitHubToken,
            ["NO_COLOR"] = "1"
        };

    private static IReadOnlyList<PullRequestFileDto> ParseFiles(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

        if (root.ValueKind == JsonValueKind.Array
            && root.GetArrayLength() > 0
            && root[0].ValueKind == JsonValueKind.Array)
        {
            return root.EnumerateArray()
                .SelectMany(page => page.Deserialize<PullRequestFileDto[]>(options) ?? Array.Empty<PullRequestFileDto>())
                .ToArray();
        }

        return JsonSerializer.Deserialize<PullRequestFileDto[]>(json, options) ?? Array.Empty<PullRequestFileDto>();
    }

    private static string? Truncate(string? value, int maxCharacters)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxCharacters)
        {
            return value;
        }

        return value[..maxCharacters] + "\n[diff truncated]";
    }
}
