using System.Text.Json;
using PullRequestCopilotReview.Interfaces;
using PullRequestCopilotReview.Models;

namespace PullRequestCopilotReview.Services;

public sealed class GitHubClient : IGitHubClient
{
    private readonly ICommandRunner _commandRunner;
    private readonly IConfigurationHelper _configuration;
    private readonly IDiffParser _diffParser;
    private readonly ILogger _logger;

    public GitHubClient(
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
            // Triggered by a different event or no label specified, do nothing
            return;
        }

        var label = context.TriggeringLabel;
        try
        {
            CommandResult result = await RunApiAsync(
                [
                    "--method", "DELETE",
                    $"repos/{context.Repository}/issues/{context.PullRequestNumber}/labels/{Uri.EscapeDataString(label)}"
                ],
                cancellationToken,
                CommandOutputLogging.CaptureOnly);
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
        var result = await RunApiAsync(
            [
                $"repos/{context.Repository}/pulls/{context.PullRequestNumber}/files?per_page=100",
                "--paginate",
                "--slurp" // Slurp all pages into a single response
            ],
            cancellationToken,
            CommandOutputLogging.CaptureOnly);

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

    public async Task<ActionSummary> PublishReviewAsync(
        PullRequestContext context,
        IReadOnlyList<PullRequestFile> files,
        ReviewResult review,
        CancellationToken cancellationToken = default)
    {
        var fallback = new List<ReviewFinding>();
        var inlinePublished = 0;

        foreach (var finding in review.Findings)
        {
            if (!files.Any(file => CanMapFindingToFile(finding, file)))
            {
                fallback.Add(finding);
                continue;
            }

            var result = await RunApiAsync(
                [
                    $"repos/{context.Repository}/pulls/{context.PullRequestNumber}/comments",
                    "--method", "POST",
                    "-f", $"body={FormatFinding(finding)}",
                    "-f", $"commit_id={context.HeadSha}",
                    "-f", $"path={finding.File}",
                    "-F", $"line={finding.Line}",
                    "-f", "side=RIGHT"
                ],
                cancellationToken);

            if (result.ExitCode == 0)
            {
                inlinePublished++;
            }
            else
            {
                fallback.Add(finding);
            }
        }

        var body = FormatSummary(review, fallback);
        var summaryResult = await RunApiAsync(
            [
                $"repos/{context.Repository}/issues/{context.PullRequestNumber}/comments",
                "--method",
                "POST",
                "-f",
                $"body={body}"
            ],
            cancellationToken);

        if (summaryResult.ExitCode != 0)
        {
            throw new ControlledFailureException(ExitCodes.GitHubFailure, $"Failed to publish review summary: {summaryResult.StandardError.Trim()}");
        }

        return new ActionSummary(inlinePublished, fallback);
    }

    public IReadOnlyDictionary<string, string> GitHubEnvironment()
        => new Dictionary<string, string>
        {
            ["GH_TOKEN"] = _configuration.GitHubToken,
            ["GITHUB_TOKEN"] = _configuration.GitHubToken,
            ["NO_COLOR"] = "1"
        };

    public static bool CanMapFindingToFile(ReviewFinding finding, PullRequestFile file)
        => string.Equals(finding.File.Replace('\\', '/'), file.FileName.Replace('\\', '/'), StringComparison.OrdinalIgnoreCase)
           && file.Hunks.Any(hunk => hunk.NewLines.Contains(finding.Line));

    private Task<CommandResult> RunApiAsync(
        IReadOnlyList<string> arguments,
        CancellationToken cancellationToken,
        CommandOutputLogging standardOutputLogging = CommandOutputLogging.Stream)
        => _commandRunner.RunAsync(
            new CommandSpec(
                "gh",
                ["api", .. arguments],
                GitHubEnvironment(),
                WorkingDirectory: _configuration.Workspace,
                StandardOutputLogging: standardOutputLogging),
            cancellationToken);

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

    private static string FormatSummary(ReviewResult review, IReadOnlyList<ReviewFinding> fallbackFindings)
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
            lines.AddRange(findings.Select(FormatFinding));
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatFinding(ReviewFinding finding)
        => $"**{finding.Severity}** `{finding.File}:{finding.Line}` - {finding.Title}{Environment.NewLine}{finding.Body}";

    private static string? Truncate(string? value, int maxCharacters)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxCharacters)
        {
            return value;
        }

        return value[..maxCharacters] + "\n[diff truncated]";
    }
}
